// Built-in e-book conversions, no external program: EPUB, MOBI / AZW / AZW3 / PRC and FB2 are read into the document
// model and written as EPUB, TXT, HTML, Markdown or FB2 (PDF and images go through the built-in PDF renderer,
// RhwpConverter); HTML, Markdown, TXT and DOCX become e-books too.
// Formats only calibre read or wrote (LIT, LRF, PDB, MOBI / AZW3 output, ...) are no longer converted (phiếu TG1 G2);
// KEPUB, comics (CBZ / CBR / CB7 / CBT / CBC), HTMLZ / TXTZ and AZW4 are no formats of TsuFiles (phiếu TG4 G4d).

using System.Text;
using TsuFiles.Core.Conversion;
using TsuFiles.Engines.Hwp.Hwpx;
using TsuFiles.Engines.Hwp.Hwpx.Docx;
using TsuFiles.Engines.Infrastructure;
using TsuFiles.Engines.Text;

namespace TsuFiles.Engines.Ebooks;

/// <summary>E-book conversions without external programs.</summary>
public sealed class EbookConverter : IConverter
{
    /// <summary>E-book formats read into the document model.</summary>
    private static readonly string[] BookReaders = ["epub", "mobi", "azw3", "azw", "prc", "fb2"];

    /// <summary>Formats written from the document model.</summary>
    private static readonly string[] BookWriters = ["epub", "txt", "html", "md", "fb2"];

    /// <summary>Documents that become e-books (their other conversions belong to the document engines).</summary>
    private static readonly string[] DocumentReaders = ["html", "md", "txt", "docx"];

    private static readonly string[] EbookWriters = ["epub", "fb2"];

    public string Id => "ebook";
    public string DisplayName => "E-books (built-in)";
    public int MaxParallelism => 0;

    public IReadOnlyList<ConversionEdge> Edges { get; } =
    [
        .. BookReaders.SelectMany(from => BookWriters.Where(to => to != from)
            .Select(to => new ConversionEdge(from, to, to == "md" ? 12 : 10))),
        .. DocumentReaders.SelectMany(from => EbookWriters.Select(to => new ConversionEdge(from, to))),
        // HTML → TXT has no other built-in route; HTML → Markdown is the only route there.
        new("html", "txt"),
        new("html", "md", 14),
    ];

    public EngineStatus GetStatus() => EngineStatus.Available("EPUB, MOBI / AZW3, FB2",
        $"{EngineVersions.BuiltIn} · {EngineVersions.Library("AngleSharp", typeof(AngleSharp.BrowsingContext))}");

    public Task<IReadOnlyList<string>> ConvertAsync(ConversionStep step, IProgress<double>? progress, CancellationToken cancellationToken) =>
        Task.Run(() => Convert(step, progress, cancellationToken), cancellationToken);

    private static IReadOnlyList<string> Convert(ConversionStep step, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        progress?.Report(0.05);
        var work = EbookFiles.NewFolder(step.WorkDirectory, "ebook");
        var book = Read(step, work, cancellationToken);
        progress?.Report(0.5);
        cancellationToken.ThrowIfCancellationRequested();
        var output = step.Output.Allocate(step.To);
        if (output is null)
            return [];
        Write(book, step, output, work);
        progress?.Report(1);
        return [output];
    }

    private static Book Read(ConversionStep step, string work, CancellationToken cancellationToken)
    {
        var input = step.InputPath;
        var media = Path.Combine(work, "media");
        switch (step.From)
        {
            case "epub":
                return EpubReader.ReadBook(input, work, cancellationToken);
            case "mobi" or "azw3" or "azw" or "prc":
                return MobiReader.ReadBook(input, work, cancellationToken);
            case "fb2":
                return Fb2Reader.ReadBook(input, work);
            case "html":
                {
                    var document = HtmlReader.Read(input, media);
                    return new Book(document, new BookMetadata { Title = document.Title });
                }
            case "md":
                {
                    var document = MarkdownReader.Read(Hwp.Hwpx.DocumentReaders.DecodeText(File.ReadAllBytes(input)), Path.GetDirectoryName(Path.GetFullPath(input))!);
                    return new Book(document, new BookMetadata { Title = document.Title });
                }
            case "txt":
                return new Book(PlainText.ToDocument(Hwp.Hwpx.DocumentReaders.DecodeText(File.ReadAllBytes(input))), new BookMetadata());
            case "docx":
                {
                    var document = DocxReader.Read(input, media);
                    return new Book(document, new BookMetadata { Title = document.Title });
                }
            default:
                throw new NotSupportedException($"{step.From} → {step.To}");
        }
    }

    private static void Write(Book book, ConversionStep step, string output, string work)
    {
        switch (step.To)
        {
            case "epub":
                EpubWriter.Write(book, output, step.InputPath, work);
                break;
            case "txt":
                File.WriteAllText(output, PlainTextWriter.Write(book.Document), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
                break;
            case "html":
                {
                    // One self-contained page: pictures are embedded as data: URIs.
                    var images = EbookFiles.NewFolder(work, "html-images");
                    var page = XhtmlWriter.Write(book.Document, new XhtmlOptions { ImageSource = path => DataUri(path, images) }).Single();
                    File.WriteAllText(output, XhtmlWriter.Page(book.DisplayTitle(step.InputPath), page.Body, book.DisplayLanguage(), null, epub: false), new UTF8Encoding(false));
                    break;
                }
            case "md":
                {
                    Func<string, string?> pictures = step.Preset.Document.LeaveOutPictures ? _ => null : new MarkdownPictures(output, step.Output, work).Add;
                    File.WriteAllText(output, MarkdownWriter.Write(book.Document, pictures), new UTF8Encoding(false));
                    break;
                }
            case "fb2":
                Fb2Writer.Write(book, output, step.InputPath, work);
                break;
            default:
                throw new NotSupportedException($"{step.From} → {step.To}");
        }
    }

    private static string? DataUri(string path, string convertFolder) =>
        EbookFiles.CommonImage(path, convertFolder, gifAndSvg: true) is ({ } file, { } mediaType)
            ? $"data:{mediaType};base64,{System.Convert.ToBase64String(File.ReadAllBytes(file))}"
            : null;
}
