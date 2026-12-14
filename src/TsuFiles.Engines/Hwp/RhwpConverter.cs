// The built-in document → PDF renderer: a file of any format DocumentReaders reads (DOCX, XLSX, PPTX, TXT, Markdown,
// HTML, EPUB, ...) is read into the document model, written as a temporary HWPX package (HwpxWriter) and drawn to PDF
// by the rhwp command line tool (MIT, https://github.com/edwardkim/rhwp), bundled under engines/rhwp. HWP and HWPX are
// no formats of TsuFiles any more (phiếu TG1 G3a): the HWPX file never leaves the job's work folder.
//
// rhwp draws text one character after the other, left to right, without OpenType shaping: Arabic letters don't join
// and run the wrong way, Indic vowel signs and conjuncts come out as separate glyphs with dotted circles (issues #185,
// #202). Its PDF edges are marked Unshaped, so a document with such text (found by ComplexScripts) goes to LibreOffice,
// or is refused with that reason when LibreOffice is missing. rhwp's width tables cover only ASCII and Latin-1,
// general punctuation, math, the CJK forms and Hangul, so a letter of any other script — Polish, Turkish, Vietnamese,
// Greek, Cyrillic, ... — is laid out at a fixed half-em (rhwp#8143): such a document takes a route without rhwp when
// one exists, and is never refused for it. When rhwp draws it, RhwpInput spaces those letters to their font's width.

using System.IO.Compression;
using System.Xml;
using TsuFiles.Core.Conversion;
using TsuFiles.Core.Formats;
using TsuFiles.Engines.Ebooks;
using TsuFiles.Engines.Hwp.Hwpx;
using TsuFiles.Engines.Infrastructure;
using TsuFiles.Engines.Office;
using TsuFiles.Engines.Pdf;
using UglyToad.PdfPig;

namespace TsuFiles.Engines.Hwp;

/// <summary>Renders documents to PDF through the document model, a temporary HWPX package and rhwp.</summary>
public sealed class RhwpConverter : IConverter, ITextShapingCheck
{
    // rhwp renders text slowly: about 1 s per KB of section XML (some 4 s per page of a novel) with rhwp 0.8.7 on an
    // i7-1185G7, so a 640-page book takes some 48 minutes; export-hwpx and convert take seconds for the same book. The
    // time limit grows with the document's text, and still stops a rhwp that hangs.
    //
    // Nearly all of that time goes into the PDF backend, not the layout: the default one draws each page as SVG with
    // one text element per character and converts that to PDF, a few ms per character. Its "direct" backend paints the
    // same layout straight into the PDF 30 to 100 times faster (a 65-page workbook of 180 000 characters: 24 minutes →
    // 20-45 s), but refuses pages with what it can't paint (gradients, patterns, shadows, connectors) and takes neither
    // the generic fallback families nor the equation font of RhwpInput.PdfOptions. Documents TsuFiles writes from a
    // spreadsheet (text in table cells, borders, fills; SheetDocument) use it, with the SVG backend when it fails.
    private static readonly TimeSpan BaseTimeLimit = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan TimeLimitPerMegabyte = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan MaxTimeLimit = TimeSpan.FromMinutes(60);

    /// <summary>Usual rendering time per MB of section XML, when the characters can't be counted.</summary>
    private static readonly TimeSpan TypicalPerMegabyte = TimeSpan.FromMinutes(15);

    /// <summary>
    /// Usual rendering time per drawn character with the SVG and the direct backend (drives the progress estimate).
    /// Characters, not XML, set the pace: a table cell takes some 600 bytes of XML for a few characters.
    /// </summary>
    private static readonly TimeSpan TypicalPerCharacter = TimeSpan.FromMilliseconds(3.5);
    private static readonly TimeSpan TypicalPerCharacterDirect = TimeSpan.FromMilliseconds(0.2);

    private static readonly TimeSpan TypicalDuration = TimeSpan.FromSeconds(1.5);

    /// <summary>Above this many characters (some 6 minutes with the SVG backend) a direct PDF isn't drawn again.</summary>
    private const long MostToRedraw = 100_000;

    private string? _exe;

    public string Id => "rhwp";
    public string DisplayName => "rhwp";
    public int MaxParallelism => 2;

    /// <summary>
    /// What reading the source and writing the HWPX cost before rhwp draws it (the former HWPX writer's edge): with
    /// rhwp's own 10 the route costs 20, so Microsoft Office (0), a LibreOffice chosen for the format (10) and the
    /// DOCX writer still win, and LibreOffice as the fallback (25) doesn't. A PDF isn't redrawn through its text.
    /// </summary>
    private const int Cost = 20;

    public IReadOnlyList<ConversionEdge> Edges { get; } =
        DocumentReaders.BuiltInFormats
            .Where(from => from != "pdf")
            .Select(from => new ConversionEdge(from, "pdf", Cost, Unshaped: true)).ToList();

    /// <summary>
    /// The scripts in the source's text that rhwp can't draw: one that needs shaping, and one it draws but has no
    /// widths for — letters outside ASCII and Latin-1 other than the full-width CJK it estimates at an em
    /// (rhwp#8143). Both answers come from one pass over the source (DOCX, TXT, Markdown, HTML, PPTX, XLSX, EPUB, ...).
    /// </summary>
    public TextScripts ScanScripts(string sourcePath, string sourceFormat)
    {
        var (shaping, unmeasured) = ComplexScripts.FindBothInFile(sourcePath, sourceFormat);
        return new TextScripts(shaping, unmeasured);
    }

    public EngineStatus GetStatus()
    {
        _exe = Locate();
        return _exe is null ? EngineStatus.Unavailable("engine.reason.not_installed") : EngineStatus.Available(_exe, EngineVersions.Component("rhwp"));
    }

    public async Task<IReadOnlyList<string>> ConvertAsync(ConversionStep step, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        var exe = _exe ?? Locate() ?? throw new InvalidOperationException("rhwp was not found.");
        var temp = Path.Combine(step.WorkDirectory, $"rhwp-{Guid.NewGuid():N}.pdf");
        var sheet = false;
        try
        {
            // The HWPX holds template fonts the user's document never asked for: the source's own fonts are checked.
            if (DocumentFonts.Missing(step.OriginalSourcePath ?? step.InputPath) is [_, ..] missing)
                step.MissingFonts?.Invoke(missing);
            var input = await PrepareAsync(step, cancellationToken);
            var text = TextSize(input);
            var characters = Characters(input);
            progress?.Report(0.1);

            sheet = UsesDirectBackend(step.OriginalSourcePath ?? step.InputPath);
            if (sheet)
            {
                ProcessResult direct;
                using (ProgressEstimate.Start(progress, Typical(characters, text, direct: true)))
                    direct = await ProcessRunner.RunAsync(exe, ["export-pdf", input, "-o", temp, "--backend", "direct"], TimeLimit(text), cancellationToken);
                if (direct.ExitCode == 0 && Written(temp) && !DropsCharacters(temp, characters))
                    return Finish(step, temp, sheet, progress, cancellationToken);
                File.Delete(temp); // the SVG backend draws what the direct one refused or left out
            }

            string[] arguments = ["export-pdf", input, "-o", temp, .. RhwpInput.PdfOptions()];
            ProcessResult result;
            using (ProgressEstimate.Start(progress, Typical(characters, text, direct: false)))
                result = await ProcessRunner.RunAsync(exe, arguments, TimeLimit(text), cancellationToken);
            if (!Written(temp))
                throw new InvalidOperationException($"rhwp failed (exit {result.ExitCode}). {result.StandardError.Trim()}");
        }
        catch (TimeoutException ex)
        {
            throw new ConversionRefusedException("error.rhwp_timeout", ex.Message);
        }

        return Finish(step, temp, sheet, progress, cancellationToken);
    }

    /// <summary>
    /// Whether a PDF of the direct backend draws fewer than the document's <paramref name="characters"/>. That backend
    /// has no fallback font: when the font it settled on lacks a character it leaves it out, where the SVG backend takes
    /// another font for it (issue #993: Chinese cells drawn in a Korean font). Above <see cref="MostToRedraw"/> characters
    /// the PDF stays as it is, since the SVG backend would take far longer than any wait for a few characters is worth.
    /// </summary>
    internal static bool DropsCharacters(string pdf, long? characters)
    {
        if (characters is not { } expected || expected > MostToRedraw)
            return false;
        try
        {
            using var document = PdfDocument.Open(pdf, new ParsingOptions { UseLenientParsing = true, SkipMissingFonts = true });
            long drawn = 0;
            foreach (var page in document.GetPages())
            {
                drawn += page.Letters.Count(letter => !string.IsNullOrWhiteSpace(letter.Value));
                if (drawn >= expected)
                    return false;
            }
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return false; // PdfPig can't read it: the PDF rhwp wrote may still be fine
        }
    }

    /// <summary>
    /// Moves the PDF rhwp wrote to the output. A spreadsheet's PDF gets <see cref="PdfTextFlow"/> first: its wide,
    /// sparse tables made PDF readers take the lines as running down.
    /// </summary>
    private static IReadOnlyList<string> Finish(ConversionStep step, string temp, bool sheet, IProgress<double>? progress,
        CancellationToken cancellationToken)
    {
        if (sheet)
            PdfTextFlow.Mark(temp, cancellationToken);
        var target = step.Output.Allocate(step.To);
        if (target is null)
            return [];
        File.Move(temp, target, overwrite: true);
        progress?.Report(1);
        return [target];
    }

    private static bool Written(string path) => File.Exists(path) && new FileInfo(path).Length > 0;

    /// <summary>
    /// Whether the PDF of a document converted from <paramref name="sourcePath"/> is drawn with rhwp's direct backend:
    /// one TsuFiles wrote from a spreadsheet.
    /// </summary>
    internal static bool UsesDirectBackend(string sourcePath) =>
        FormatRegistry.Detect(sourcePath) is { } format && SheetDocument.SourceFormats.Contains(format.Id);

    /// <summary>
    /// The document rhwp renders: the source read into the document model and written as an HWPX package in the work
    /// folder, then a copy with the fixes of <see cref="RhwpInput"/> (fonts, shape sizes, equation scripts, tables
    /// floating in cells) when it needs any.
    /// </summary>
    private static async Task<string> PrepareAsync(ConversionStep step, CancellationToken cancellationToken)
    {
        // An HWPX this renderer wrote earlier (kept for a support case, or by the tests): drawn as it is.
        if (step.From == "hwpx")
            return RhwpInput.Prepare(step.InputPath, step.WorkDirectory) ?? step.InputPath;
        var document = await DocumentReaders.ReadAsync(step.InputPath, step.From, step.WorkDirectory, cancellationToken,
            ocrLayer: step.Preset.Pdf.Ocr);
        var hwpx = Path.Combine(step.WorkDirectory, $"rhwp-{Guid.NewGuid():N}.hwpx");
        HwpxWriter.Write(document, hwpx);
        return RhwpInput.Prepare(hwpx, step.WorkDirectory) ?? hwpx;
    }

    /// <summary>How long one rhwp run on a document with <paramref name="textBytes"/> of text may take.</summary>
    internal static TimeSpan TimeLimit(long textBytes)
    {
        var limit = BaseTimeLimit + TimeLimitPerMegabyte * (textBytes / 1048576.0);
        return limit < MaxTimeLimit ? limit : MaxTimeLimit;
    }

    /// <summary>The usual time of an <c>export-pdf</c> run: by its characters, else by its text size.</summary>
    internal static TimeSpan Typical(long? characters, long textBytes, bool direct)
    {
        var typical = characters is { } count
            ? (direct ? TypicalPerCharacterDirect : TypicalPerCharacter) * count
            : TypicalPerMegabyte * (textBytes / 1048576.0);
        return typical > TypicalDuration ? typical : TypicalDuration;
    }

    /// <summary>
    /// The characters rhwp draws in an HWPX (the text of its sections without spaces: one SVG element each), or null for
    /// a file that isn't an HWPX package.
    /// </summary>
    internal static long? Characters(string path)
    {
        try
        {
            using var zip = ZipFile.OpenRead(path);
            var sections = zip.Entries.Where(e => e.FullName.StartsWith("Contents/section", StringComparison.OrdinalIgnoreCase)
                                                  && e.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)).ToList();
            if (sections.Count == 0)
                return null;
            long count = 0;
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
            foreach (var section in sections)
            {
                using var stream = section.Open();
                using var reader = XmlReader.Create(stream, settings);
                var depth = -1; // depth of the hp:t element being read, -1 outside one
                while (reader.Read())
                {
                    if (reader.NodeType == XmlNodeType.Element && depth < 0 && reader.LocalName == "t" && !reader.IsEmptyElement)
                        depth = reader.Depth;
                    else if (reader.NodeType == XmlNodeType.EndElement && reader.Depth == depth)
                        depth = -1;
                    else if (depth >= 0 && reader.NodeType is XmlNodeType.Text or XmlNodeType.CDATA)
                        foreach (var c in reader.Value)
                            if (!char.IsWhiteSpace(c))
                                count++;
                }
            }
            return count;
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException or XmlException)
        {
            return null; // not a readable package: the text size stands in
        }
    }

    /// <summary>
    /// The size of a document's text, which rendering time follows: the unpacked section XML of an HWPX (pictures left
    /// out), else three times the file (body text deflates to about a third).
    /// </summary>
    internal static long TextSize(string path)
    {
        try
        {
            using var zip = ZipFile.OpenRead(path);
            var sections = zip.Entries
                .Where(e => e.FullName.StartsWith("Contents/section", StringComparison.OrdinalIgnoreCase)
                            && e.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
                .Sum(e => e.Length);
            if (sections > 0)
                return sections;
        }
        catch (InvalidDataException) { } // not a ZIP
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return new FileInfo(path).Length * 3;
    }

    /// <summary>TsuFiles's own copy (engines/rhwp), never one found elsewhere on the system.</summary>
    private static string? Locate() =>
        EngineEnvironment.FindBundled("rhwp") is { } bundled
            ? EngineEnvironment.FirstExisting(Path.Combine(bundled, OperatingSystem.IsWindows() ? "rhwp.exe" : "rhwp"))
            : null;
}
