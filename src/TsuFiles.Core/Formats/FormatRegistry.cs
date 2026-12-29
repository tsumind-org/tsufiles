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
        new("png", "PNG", FormatCategory.Image, ["png", "png_large"]),
        new("jpg", "JPG", FormatCategory.Image, ["jpg", "jpeg", "jpe", "jfif", "jif", "jpg_large"]),
        new("webp", "WEBP", FormatCategory.Image, ["webp"]),
        new("tiff", "TIFF", FormatCategory.Image, ["tiff", "tif"]),
        new("bmp", "BMP", FormatCategory.Image, ["bmp", "dib"]),
        new("gif", "GIF", FormatCategory.Image, ["gif"]),
        new("ico", "ICO", FormatCategory.Image, ["ico"]),
        new("avif", "AVIF", FormatCategory.Image, ["avif"]),
        new("heic", "HEIC", FormatCategory.Image, ["heic", "heif", "hif"], Writable: false),
        new("jxl", "JPEG XL", FormatCategory.Image, ["jxl"]),
        new("jp2", "JPEG 2000", FormatCategory.Image, ["jp2", "j2k", "jpf", "jpx"]),
        new("psd", "PSD", FormatCategory.Image, ["psd"]),
        new("psb", "PSB", FormatCategory.Image, ["psb"]),
        new("tga", "TGA", FormatCategory.Image, ["tga", "icb", "vda", "vst"]),
        new("ppm", "PPM", FormatCategory.Image, ["ppm", "pgm", "pbm", "pnm"]),
        new("apng", "APNG", FormatCategory.Image, ["apng"]),
        new("mng", "MNG", FormatCategory.Image, ["mng"]),
        new("qoi", "QOI", FormatCategory.Image, ["qoi"]),
        new("dds", "DDS", FormatCategory.Image, ["dds"]),
        new("pcx", "PCX", FormatCategory.Image, ["pcx"]),
        new("cur", "CUR", FormatCategory.Image, ["cur"]),
        new("xpm", "XPM", FormatCategory.Image, ["xpm"]),
        new("xbm", "XBM", FormatCategory.Image, ["xbm"]),
        new("wbmp", "WBMP", FormatCategory.Image, ["wbmp"]),
        new("pam", "PAM", FormatCategory.Image, ["pam"]),
        new("pfm", "PFM", FormatCategory.Image, ["pfm"]),
        new("sgi", "SGI", FormatCategory.Image, ["sgi", "rgb", "rgba", "bw"]),
        new("ras", "Sun Raster", FormatCategory.Image, ["ras", "sun"]),
        new("miff", "MIFF", FormatCategory.Image, ["miff"]),
        new("exr", "OpenEXR", FormatCategory.Image, ["exr"], Writable: false),
        new("hdr", "Radiance HDR", FormatCategory.Image, ["hdr"], Writable: false),
        // Read on Windows only, with its own codec (HDR screenshots of Windows are JPEG XR).
        new("jxr", "JPEG XR", FormatCategory.Image, ["jxr", "wdp", "hdp"], Writable: false),
        new("xcf", "XCF", FormatCategory.Image, ["xcf"], Writable: false),
        new("raw", "RAW", FormatCategory.Image,
            ["dng", "cr2", "cr3", "crw", "nef", "nrw", "arw", "srf", "sr2", "orf", "rw2", "raf", "pef", "dcr", "kdc",
             "erf", "mos", "mrw", "x3f", "3fr", "fff", "iiq", "mef", "rwl", "srw", "raw"], Writable: false),

        // PDF
        new("pdf", "PDF", FormatCategory.Pdf, ["pdf"]),

        // Word processing
        new("docx", "DOCX", FormatCategory.Document, ["docx"]),
        new("docm", "DOCM", FormatCategory.Document, ["docm"]),
        new("dotx", "DOTX", FormatCategory.Document, ["dotx"]),
        new("dotm", "DOTM", FormatCategory.Document, ["dotm"]),
        new("doc", "DOC", FormatCategory.Document, ["doc"]),
        new("dot", "DOT", FormatCategory.Document, ["dot"], Writable: false),
        new("odt", "ODT", FormatCategory.Document, ["odt"]),
        new("fodt", "FODT", FormatCategory.Document, ["fodt"]),
        new("ott", "OTT", FormatCategory.Document, ["ott"]),
        new("rtf", "RTF", FormatCategory.Document, ["rtf"]),
        new("wps", "WPS", FormatCategory.Document, ["wps"], Writable: false),
        new("wpd", "WPD", FormatCategory.Document, ["wpd"], Writable: false),
        new("lwp", "LWP", FormatCategory.Document, ["lwp"], Writable: false),
        new("abw", "ABW", FormatCategory.Document, ["abw", "zabw"], Writable: false),
        new("pages", "Pages", FormatCategory.Document, ["pages"], Writable: false),
        new("sdw", "SDW", FormatCategory.Document, ["sdw"], Writable: false),
        new("cwk", "ClarisWorks", FormatCategory.Document, ["cwk"], Writable: false),
        new("mcw", "MacWrite", FormatCategory.Document, ["mcw"], Writable: false),
        new("602", "T602", FormatCategory.Document, ["602"], Writable: false),
        new("psw", "Pocket Word", FormatCategory.Document, ["psw"], Writable: false),

        // Spreadsheets
        new("xlsx", "XLSX", FormatCategory.Spreadsheet, ["xlsx"]),
        new("xlsm", "XLSM", FormatCategory.Spreadsheet, ["xlsm"]),
        new("xltx", "XLTX", FormatCategory.Spreadsheet, ["xltx"]),
        new("xls", "XLS", FormatCategory.Spreadsheet, ["xls"]),
        new("xlt", "XLT", FormatCategory.Spreadsheet, ["xlt"]),
        new("ods", "ODS", FormatCategory.Spreadsheet, ["ods"]),
        new("ots", "OTS", FormatCategory.Spreadsheet, ["ots"]),
        new("fods", "FODS", FormatCategory.Spreadsheet, ["fods"], Writable: false),
        new("csv", "CSV", FormatCategory.Spreadsheet, ["csv"]),
        new("tsv", "TSV", FormatCategory.Spreadsheet, ["tsv", "tab"]),
        new("et", "ET", FormatCategory.Spreadsheet, ["et"], Writable: false),
        new("numbers", "Numbers", FormatCategory.Spreadsheet, ["numbers"], Writable: false),
        new("sdc", "SDC", FormatCategory.Spreadsheet, ["sdc"], Writable: false),

        // Presentations
        new("pptx", "PPTX", FormatCategory.Presentation, ["pptx"]),
        new("pptm", "PPTM", FormatCategory.Presentation, ["pptm"]),
        new("potx", "POTX", FormatCategory.Presentation, ["potx"]),
        new("potm", "POTM", FormatCategory.Presentation, ["potm"]),
        new("ppsx", "PPSX", FormatCategory.Presentation, ["ppsx"]),
        new("ppt", "PPT", FormatCategory.Presentation, ["ppt", "pps", "pot"]),
        new("odp", "ODP", FormatCategory.Presentation, ["odp"]),
        new("otp", "OTP", FormatCategory.Presentation, ["otp"]),
        new("fodp", "FODP", FormatCategory.Presentation, ["fodp"], Writable: false),
        new("key", "Keynote", FormatCategory.Presentation, ["key"], Writable: false),
        new("dps", "DPS", FormatCategory.Presentation, ["dps"], Writable: false),

        // Plain text / markup
        // Text logs, source code, database schemas (DBML), proxy scripts, style sheets and settings files are read as plain
        // text, never executed, compiled or translated (issues #273, #284, #254, #388, #368, #607, #536, #630, #661, #660,
        // #864, #828, #980, #997, #854, #1176).
        new("txt", "TXT", FormatCategory.Text,
            ["txt", "log", "py", "pac", "bat", "cmd", "command", "lua", "css", "ps1", "sql", "ahk", "ini", "rsc",
             "c", "h", "cpp", "cc", "cxx", "hpp", "hh", "hxx", "cs", "dart", "hql", "dbml", "java"]),
        new("md", "Markdown", FormatCategory.Text, ["md", "markdown"]),
        new("html", "HTML", FormatCategory.Text, ["html", "htm", "xhtml"]),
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
