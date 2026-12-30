// A preset is one slice of the donut toolbar: "convert to <TargetFormat> with these options".

using System.Text.Json;
using System.Text.Json.Serialization;

namespace TsuFiles.Core.Presets;

/// <summary>What a preset is.</summary>
public enum PresetKind
{
    /// <summary>Converts files.</summary>
    Convert,

    /// <summary>
    /// A kind this version doesn't know: a group, a tool window or a copy to a folder of an earlier version, or one of a
    /// newer TsuFiles. Never run.
    /// </summary>
    Unknown,
}

/// <summary>
/// Reads an enum by name. A value this version doesn't know (a newer TsuFiles's, or a number outside the enum) becomes
/// <see cref="Unknown"/>, the first value unless a subclass says otherwise: the preset still loads, instead of the
/// whole preset file failing to read (which resets every preset to the defaults).
/// </summary>
public class LenientEnumJsonConverter<TEnum> : JsonConverter<TEnum> where TEnum : struct, Enum
{
    protected virtual TEnum Unknown => default;

    public override TEnum Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            // A name, matched whole: Enum.TryParse would also take "Left90, Rotate180" (the flags OR'd into another
            // value) or "2".
            var text = reader.GetString();
            return Enum.GetNames<TEnum>().FirstOrDefault(n => string.Equals(n, text, StringComparison.OrdinalIgnoreCase)) is { } name
                ? Enum.Parse<TEnum>(name)
                : Unknown;
        }
        return reader.TokenType == JsonTokenType.Number && reader.TryGetInt32(out var number) &&
            Enum.IsDefined((TEnum)Enum.ToObject(typeof(TEnum), number))
                ? (TEnum)Enum.ToObject(typeof(TEnum), number)
                : Unknown;
    }

    public override void Write(Utf8JsonWriter writer, TEnum value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString());
}

/// <summary>An unknown kind is never run as a conversion.</summary>
public sealed class PresetKindJsonConverter : LenientEnumJsonConverter<PresetKind>
{
    protected override PresetKind Unknown => PresetKind.Unknown;
}

/// <summary>A PDF → Word layout this version doesn't know reads as the default, the flowing one (phiếu TG6).</summary>
public sealed class PdfWordLayoutJsonConverter : LenientEnumJsonConverter<PdfWordLayout>
{
    protected override PdfWordLayout Unknown => PdfWordLayout.Flowing;
}

/// <summary>
/// A named conversion recipe. The donut toolbar shows presets; dropping files on one runs it.
/// </summary>
/// <remarks>
/// Presets are plain mutable objects so they serialize to JSON directly and the editor can bind to them.
/// Use <see cref="Clone"/> before editing so that "Cancel" can discard changes.
/// </remarks>
public sealed class Preset
{
    /// <summary>Stable identifier referenced by toolbar profiles. Never shown to users.</summary>
    public string Id { get; set; } = NewId();

    /// <summary>User-defined name. When empty, <see cref="NameKey"/> is localized and shown instead.</summary>
    public string Name { get; set; } = "";

    /// <summary>Localization key for built-in presets (e.g. <c>preset.merge_pdf</c>). Ignored when <see cref="Name"/> is set.</summary>
    public string? NameKey { get; set; }

    /// <summary>Id of the output format (see <see cref="Formats.FormatRegistry"/>).</summary>
    public string TargetFormat { get; set; } = "pdf";

    /// <summary>Options for the pictures that go into the output.</summary>
    public ImageOptions Image { get; set; } = new();

    /// <summary>Options used when the input or output is a PDF.</summary>
    public PdfOptions Pdf { get; set; } = new();

    /// <summary>Options used for office documents.</summary>
    public DocumentOptions Document { get; set; } = new();

    /// <summary>Where and how output files are written.</summary>
    public OutputRule Output { get; set; } = new();

    /// <summary>A conversion, unless it says otherwise.</summary>
    [JsonConverter(typeof(PresetKindJsonConverter))]
    public PresetKind Kind { get; set; } = PresetKind.Convert;

    /// <summary>True for a <see cref="PresetKind.Convert"/>.</summary>
    [JsonIgnore]
    public bool IsConversion => Kind == PresetKind.Convert;

    /// <summary>
    /// True if converting a <paramref name="sourceFormat"/> file recognizes its text first: asked for with
    /// <see cref="PdfOptions.Ocr"/> (a PDF or a picture into one of <see cref="PdfOptions.OcrTargets"/>), or a picture going
    /// into a target that is only useful as text (<see cref="PdfOptions.AutoOcrTargets"/>): a Word file that holds nothing
    /// but the picture is no conversion (ADR-0014). A PDF is looked into first (<see cref="Conversion.IScanDetector"/>).
    /// </summary>
    public bool RecognizesTextOf(string sourceFormat)
    {
        var picture = Formats.FormatRegistry.FindById(sourceFormat)?.Category == Formats.FormatCategory.Image;
        return Pdf.Ocr && PdfOptions.OcrTargets.Contains(TargetFormat) && (picture || sourceFormat == "pdf")
            || Pdf.AutoOcr && picture && PdfOptions.AutoOcrTargets.Contains(TargetFormat);
    }

    /// <summary>Creates a new random preset id.</summary>
    public static string NewId() => Guid.NewGuid().ToString("N")[..12];

    /// <summary>
    /// This preset without its PDF password, for copies that leave the library (history, an export).
    /// <paramref name="mark"/> records that it was taken out (<see cref="PdfOptions.PasswordLeftOut"/>).
    /// </summary>
    public Preset WithoutPassword(bool mark)
    {
        if (Pdf.Password.Length == 0 && Pdf.ProtectedPassword is null)
            return this;
        var copy = Clone();
        copy.Pdf.Password = "";
        copy.Pdf.ProtectedPassword = null;
        copy.Pdf.PasswordLeftOut = mark;
        return copy;
    }

    /// <summary>Deep copy, used by editors so changes can be cancelled.</summary>
    public Preset Clone() => new()
    {
        Id = Id,
        Name = Name,
        NameKey = NameKey,
        TargetFormat = TargetFormat,
        Image = Image.Clone(),
        Pdf = Pdf.Clone(),
        Document = Document.Clone(),
        Output = Output.Clone(),
        Kind = Kind,
    };
}

/// <summary>Options for the pictures that go into a PDF.</summary>
public sealed class ImageOptions
{
    /// <summary>JPEG quality 1-100.</summary>
    public int Quality { get; set; } = 90;

    /// <summary>Keep EXIF / XMP / ICC metadata.</summary>
    public bool KeepMetadata { get; set; } = true;

    public ImageOptions Clone() => (ImageOptions)MemberwiseClone();
}

/// <summary>Page size used when images are placed into a PDF.</summary>
public enum PdfPageSize
{
    /// <summary>Each page has the size of its image.</summary>
    FitImage,
    A4,
    Letter,
}

/// <summary>
/// How hard a PDF → PDF conversion shrinks the file: pictures are scaled down to the level's resolution and saved as
/// JPEG at its quality, the rest is compressed losslessly. Text, fonts and drawings stay as they are.
/// </summary>
public enum PdfCompression
{
    /// <summary>Pages are copied as they are.</summary>
    None,
    /// <summary>Smallest: pictures at 72 dpi (reading on screen).</summary>
    Screen,
    /// <summary>Balanced: pictures at 150 dpi (e-mail, uploads).</summary>
    Ebook,
    /// <summary>High quality: pictures at 300 dpi (printing).</summary>
    Print,
}

/// <summary>A lossless turn applied to every page of a PDF.</summary>
public enum PdfRotation
{
    None,
    Left90,
    Right90,
    Rotate180,
}

/// <summary>The paper "Pages per sheet" puts the pages on (<see cref="PdfOptions.PagesPerSheet"/>).</summary>
public enum PdfSheetPaper
{
    A4,
    Letter,
    A3,
    /// <summary>The size of the first page.</summary>
    SameAsFirstPage,
}

/// <summary>Which way a sheet of "Pages per sheet" stands.</summary>
public enum PdfSheetOrientation
{
    /// <summary>Whichever fits the first page larger.</summary>
    Auto,
    Portrait,
    Landscape,
}

/// <summary>How a PDF becomes a Word document (<see cref="PdfOptions.WordLayout"/>).</summary>
public enum PdfWordLayout
{
    /// <summary>The pages look exactly like the PDF: the drawing behind the text, every line of text at its place.</summary>
    Exact,
    /// <summary>Paragraphs, headings and tables that Word lays out again: easiest to edit, the look may change.</summary>
    Flowing,
}

/// <summary>The order the pages fill a sheet of "Pages per sheet" in.</summary>
public enum PdfSheetOrder
{
    /// <summary>Left to right, then the next row.</summary>
    AcrossFirst,
    /// <summary>Top to bottom, then the next column.</summary>
    DownFirst,
}

/// <summary>PDF related options.</summary>
public sealed class PdfOptions
{
    /// <summary>Combine all dropped files into one PDF instead of one PDF per file.</summary>
    public bool MergeIntoSingle { get; set; }

    public PdfPageSize PageSize { get; set; } = PdfPageSize.FitImage;

    /// <summary>Page margin in millimetres (ignored for <see cref="PdfPageSize.FitImage"/>).</summary>
    public double MarginMm { get; set; }

    /// <summary>Resolution used when PDF pages are rendered to images.</summary>
    public int RenderDpi { get; set; } = 150;

    /// <summary>Pages to process, e.g. <c>"1-3,5"</c>. Empty means all pages.</summary>
    public string PageRange { get; set; } = "";

    /// <summary>For PDF → PDF: write every page as its own file.</summary>
    public bool SplitPages { get; set; }

    /// <summary>For PDF → PDF: rotate every selected page without rendering it.</summary>
    [JsonConverter(typeof(LenientEnumJsonConverter<PdfRotation>))]
    public PdfRotation Rotation { get; set; }

    /// <summary>
    /// For PDF → PDF: put this many pages on each sheet ("Pages per sheet", N-up, #737), one of
    /// <see cref="SheetLayouts"/>; 0 keeps one page per sheet.
    /// </summary>
    public int PagesPerSheet { get; set; }

    /// <summary>The numbers of pages per sheet offered.</summary>
    public static readonly IReadOnlyList<int> SheetLayouts = [2, 4, 6, 8, 9];

    /// <summary>With <see cref="PagesPerSheet"/>: the paper.</summary>
    [JsonConverter(typeof(LenientEnumJsonConverter<PdfSheetPaper>))]
    public PdfSheetPaper SheetPaper { get; set; }

    /// <summary>With <see cref="PagesPerSheet"/>: which way the sheet stands.</summary>
    [JsonConverter(typeof(LenientEnumJsonConverter<PdfSheetOrientation>))]
    public PdfSheetOrientation SheetOrientation { get; set; }

    /// <summary>With <see cref="PagesPerSheet"/>: the order the pages fill a sheet in.</summary>
    [JsonConverter(typeof(LenientEnumJsonConverter<PdfSheetOrder>))]
    public PdfSheetOrder SheetOrder { get; set; }

    /// <summary>With <see cref="PagesPerSheet"/>: the space around the edge of each sheet, in millimetres.</summary>
    public double SheetMarginMm { get; set; } = 10;

    /// <summary>With <see cref="PagesPerSheet"/>: the space between the pages, in millimetres.</summary>
    public double SheetGapMm { get; set; } = 5;

    /// <summary>With <see cref="PagesPerSheet"/>: a thin line around each page.</summary>
    public bool SheetBorders { get; set; }

    /// <summary>True when PDF pages are put several to a sheet (<see cref="PagesPerSheet"/>).</summary>
    [JsonIgnore]
    public bool MakesSheets => PagesPerSheet > 1;

    /// <summary>For PDF → image: stack the pages into one tall image instead of one image per page.</summary>
    public bool CombinePages { get; set; }

    /// <summary>
    /// With <see cref="CombinePages"/>: cut the blank space above and below each page's content (a small margin stays),
    /// so the pages follow each other without wide white gaps.
    /// </summary>
    public bool TrimPageMargins { get; set; }

    /// <summary>
    /// With <see cref="CombinePages"/>: when the stack is taller than the format stores (JPG 65,500 px, WebP 16,383 px),
    /// write several images split between pages instead of scaling the stack down.
    /// </summary>
    public bool SplitTallImage { get; set; }

    /// <summary>
    /// For PDF → PDF: make the file smaller (also with a page range or one file per page). A level from a newer TsuFiles
    /// reads as <see cref="PdfCompression.None"/>.
    /// </summary>
    [JsonConverter(typeof(LenientEnumJsonConverter<PdfCompression>))]
    public PdfCompression Compression { get; set; }

    /// <summary>
    /// For PDF → PDF: drop the document information (title, author, dates, creator) and every XMP packet. Pages,
    /// links, bookmarks and form fields stay as they are.
    /// </summary>
    public bool RemoveMetadata { get; set; }

    /// <summary>Text written large and faint across every page of a PDF ("DRAFT", "CONFIDENTIAL"); empty for none.</summary>
    public string Watermark { get; set; } = "";

    /// <summary>"1 / 5" at the bottom of every page of a PDF.</summary>
    public bool PageNumbers { get; set; }

    /// <summary>
    /// A password the PDF opens with (AES-256); empty for none. On Windows the preset file holds it encrypted for the
    /// user (<see cref="ProtectedPassword"/>), never as text.
    /// </summary>
    public string Password { get; set; } = "";

    /// <summary>
    /// The <see cref="Password"/> as the preset file keeps it of TsuFiles up to 26.12.2602. In memory only when
    /// it could not be decrypted (a file from another computer or user): kept as it is, with <see cref="PasswordLeftOut"/>.
    /// </summary>
    public string? ProtectedPassword { get; set; }

    /// <summary>
    /// The <see cref="Password"/> was left out of this copy (the one history keeps to convert failed files again): a
    /// retry takes it from the preset again, and fails rather than write a PDF without it.
    /// </summary>
    public bool PasswordLeftOut { get; set; }

    /// <summary>A PDF this preset writes gets a watermark, page numbers or a password (<see cref="Conversion.IPdfFinisher"/>).</summary>
    [JsonIgnore]
    public bool FinishesPdf => !string.IsNullOrWhiteSpace(Watermark) || PageNumbers || Password.Length > 0 || PasswordLeftOut;

    /// <summary>Formats text read from scans can go into (<see cref="Ocr"/>): those TsuFiles writes from a PDF's text itself.</summary>
    public static readonly IReadOnlyList<string> OcrTargets = ["pdf", "docx", "xlsx"];

    /// <summary>
    /// Targets whose result is only useful as text: a PDF made of scanned pages is recognized for them without the user
    /// switching <see cref="Ocr"/> on (<see cref="Conversion.JobQueue"/> asks <see cref="Conversion.IScanDetector"/> first), so a scan never
    /// becomes a Word file holding nothing but pictures. Not "pdf": a PDF stays as it is unless asked.
    /// </summary>
    public static readonly IReadOnlyList<string> AutoOcrTargets = ["docx", "xlsx"];

    /// <summary>
    /// Recognize the text of scanned pages and pictures with Tesseract (<see cref="Preset.RecognizesTextOf"/>): a PDF
    /// gets a searchable text layer, a DOCX or XLSX gets the text. Pages that already have text stay as
    /// they are.
    /// </summary>
    public bool Ocr { get; set; }

    /// <summary>
    /// A PDF with scanned pages going to a target of <see cref="AutoOcrTargets"/> is recognized even with <see cref="Ocr"/>
    /// off, so the Word file holds editable text. False keeps the pages as pictures (a preset that wants exactly that).
    /// </summary>
    public bool AutoOcr { get; set; } = true;

    /// <summary>
    /// With <see cref="Ocr"/>: the language of the text as a Tesseract code (<c>eng</c>, <c>deu</c>, <c>chi_sim</c>); text
    /// that mixes languages has several, the main one first, joined with <c>+</c> as Tesseract takes them (<c>chi_sim+eng</c>).
    /// </summary>
    public string OcrLanguage { get; set; } = "vie";

    /// <summary>
    /// For PDF → DOCX: <see cref="PdfWordLayout.Flowing"/> (the default since settings schema 90, phiếu TG6) writes the
    /// text as paragraphs and tables that Word lays out again, <see cref="PdfWordLayout.Exact"/> keeps every page as the
    /// PDF draws it (lines, boxes, colours, pictures and signatures behind the text, each line of text at its place, in
    /// text boxes: Word's dark mode showed their text white on the white page). A preset saved without the option reads
    /// as Flowing. The recognized text of scans is written flowing in either layout.
    /// </summary>
    [JsonConverter(typeof(PdfWordLayoutJsonConverter))]
    public PdfWordLayout WordLayout { get; set; } = PdfWordLayout.Flowing;

    public PdfOptions Clone() => (PdfOptions)MemberwiseClone();
}

/// <summary>Options for office documents.</summary>
public sealed class DocumentOptions
{
    /// <summary>Export PDF/A (archival) when producing PDF from documents.</summary>
    public bool PdfA { get; set; }

    public DocumentOptions Clone() => (DocumentOptions)MemberwiseClone();
}
