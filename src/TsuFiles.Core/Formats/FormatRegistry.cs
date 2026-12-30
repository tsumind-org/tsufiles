// Central list of supported formats and extension lookup.
// To add a new format: add one line to Known and give at least one converter an edge for it.

namespace TsuFiles.Core.Formats;

/// <summary>Lookup table of every format TsuFiles knows about.</summary>
public static class FormatRegistry
{
    /// <summary>All known formats. Order is the order shown in format pickers.</summary>
    public static IReadOnlyList<FileFormat> Known { get; } =
    [
        // Raster images
        new("png", "PNG", FormatCategory.Image, ["png", "png_large"], Writable: false),
        new("jpg", "JPG", FormatCategory.Image, ["jpg", "jpeg", "jpe", "jfif", "jif", "jpg_large"], Writable: false),
        new("webp", "WEBP", FormatCategory.Image, ["webp"], Writable: false),
        new("tiff", "TIFF", FormatCategory.Image, ["tiff", "tif"], Writable: false),
        new("bmp", "BMP", FormatCategory.Image, ["bmp", "dib"], Writable: false),
        new("gif", "GIF", FormatCategory.Image, ["gif"], Writable: false),
        new("heic", "HEIC", FormatCategory.Image, ["heic", "heif", "hif"], Writable: false),

        // PDF
        new("pdf", "PDF", FormatCategory.Pdf, ["pdf"]),

        // Word
        new("docx", "DOCX", FormatCategory.Document, ["docx"]),
        new("doc", "DOC", FormatCategory.Document, ["doc"], Writable: false),

        // Excel
        new("xlsx", "XLSX", FormatCategory.Spreadsheet, ["xlsx"]),
        new("xls", "XLS", FormatCategory.Spreadsheet, ["xls"], Writable: false),
    ];

    private static readonly Dictionary<string, FileFormat> ById =
        Known.ToDictionary(f => f.Id, StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, FileFormat> ByExtension =
        Known.SelectMany(f => f.Extensions.Select(e => (e, f)))
             .ToDictionary(x => x.e, x => x.f, StringComparer.OrdinalIgnoreCase);

    /// <summary>Returns the format with the given id, or <c>null</c>.</summary>
    public static FileFormat? FindById(string id) => ById.GetValueOrDefault(id);

    /// <summary>Returns the format with the given id or throws if it is unknown.</summary>
    public static FileFormat Get(string id) =>
        FindById(id) ?? throw new KeyNotFoundException($"Unknown format id '{id}'.");

    /// <summary>Returns the format for an extension (with or without the leading dot), or <c>null</c>.</summary>
    public static FileFormat? FindByExtension(string extension) =>
        extension.TrimStart('.') is { Length: > 0 } ext ? ByExtension.GetValueOrDefault(ext) : null;

    /// <summary>Detects the format of a file from its extension, or <c>null</c> if it is not supported.</summary>
    public static FileFormat? Detect(string path) => FindByExtension(ExtensionOf(path));

    /// <summary>The extension of <paramref name="path"/> without the dot ("photo.jpg" → "jpg").</summary>
    public static string ExtensionOf(string path) => Path.GetExtension(path).TrimStart('.');

    /// <summary>The file name without its extension: "report.docx" → "report".</summary>
    public static string NameWithoutExtension(string path)
    {
        var name = Path.GetFileName(path);
        var extension = ExtensionOf(name);
        return extension.Length == 0 ? name : name[..^(extension.Length + 1)];
    }
}
