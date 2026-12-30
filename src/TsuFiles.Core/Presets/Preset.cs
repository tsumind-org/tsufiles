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
            // A name, matched whole: Enum.TryParse would also take "Exact, Flowing" (the flags OR'd into another value)
            // or "2".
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
public sealed class Preset : IJsonOnDeserialized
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

    /// <summary>
    /// What a preset of an earlier version asked for that TsuFiles no longer does (<see cref="RemovedOptions"/>), kept so
    /// the history doesn't forget it.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Removed { get; set; }

    void IJsonOnDeserialized.OnDeserialized() => Removed = RemovedOptions.OfPreset(Removed);

    /// <summary>True when an option that was removed would have changed the result.</summary>
    [JsonIgnore]
    public bool AsksForRemovedOptions => Removed is { Count: > 0 } || Pdf.Removed is { Count: > 0 } || Image.Removed is { Count: > 0 };

    /// <summary>Creates a new random preset id.</summary>
    public static string NewId() => Guid.NewGuid().ToString("N")[..12];

    /// <summary>Deep copy, used by editors so changes can be cancelled.</summary>
    public Preset Clone() => new()
    {
        Id = Id,
        Name = Name,
        NameKey = NameKey,
        TargetFormat = TargetFormat,
        Image = Image.Clone(),
        Pdf = Pdf.Clone(),
        Removed = Removed,
        Output = Output.Clone(),
        Kind = Kind,
    };
}

/// <summary>Options for the pictures that go into a PDF.</summary>
public sealed class ImageOptions : IJsonOnDeserialized
{
    /// <summary>JPEG quality 1-100.</summary>
    public int Quality { get; set; } = 90;

    /// <summary>As <see cref="Preset.Removed"/>, for the picture options.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Removed { get; set; }

    void IJsonOnDeserialized.OnDeserialized() => Removed = RemovedOptions.OfImage(Removed);

    public ImageOptions Clone() => (ImageOptions)MemberwiseClone();
}

/// <summary>How a PDF becomes a Word document (<see cref="PdfOptions.WordLayout"/>).</summary>
public enum PdfWordLayout
{
    /// <summary>The pages look exactly like the PDF: the drawing behind the text, every line of text at its place.</summary>
    Exact,
    /// <summary>Paragraphs, headings and tables that Word lays out again: easiest to edit, the look may change.</summary>
    Flowing,
}

/// <summary>PDF related options.</summary>
public sealed class PdfOptions : IJsonOnDeserialized
{
    /// <summary>Combine all dropped files into one PDF instead of one PDF per file.</summary>
    public bool MergeIntoSingle { get; set; }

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

    /// <summary>As <see cref="Preset.Removed"/>, for the PDF options.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Removed { get; set; }

    void IJsonOnDeserialized.OnDeserialized() => Removed = RemovedOptions.OfPdf(Removed);

    public PdfOptions Clone() => (PdfOptions)MemberwiseClone();
}
