// The conversions TsuFiles offers and the donut of each kind of file (ADR-0014): fixed, the same for everyone.

using TsuFiles.Core.Formats;
using TsuFiles.Core.Profiles;

namespace TsuFiles.Core.Presets;

/// <summary>Built-in presets and profiles.</summary>
public static class BuiltInData
{
    /// <summary>Special target format meaning "same format as the source file".</summary>
    public const string SameAsSource = "*";

    /// <summary>The formats TsuFiles converts to (ADR-0014): Word, Excel and PDF.</summary>
    public static IReadOnlyList<string> Targets { get; } = ["docx", "xlsx", "pdf"];

    /// <summary>
    /// Whether TsuFiles still makes what <paramref name="preset"/> does (ADR-0014: Word, Excel or PDF). The history keeps
    /// the presets of earlier versions, which also made pictures, videos or archives; those aren't run again.
    /// </summary>
    public static bool Offers(Preset preset) => preset.IsConversion
        && Targets.Contains(preset.TargetFormat, StringComparer.OrdinalIgnoreCase);

    /// <summary>Whether a preset accepts folders without converting their individual files.</summary>
    public static bool AcceptsFolders(Preset preset) => preset.PacksIntoOneArchive;

    /// <summary>Creates the conversions: Word, Excel, PDF, one PDF of several files, and a PDF with recognized text.</summary>
    public static List<Preset> CreatePresets() =>
    [
        new() { Id = "to-pdf", Name = "PDF", TargetFormat = "pdf" },
        new() { Id = "to-docx", NameKey = "preset.word", TargetFormat = "docx" },
        new() { Id = "to-xlsx", NameKey = "preset.excel", TargetFormat = "xlsx" },
        new()
        {
            Id = "merge-pdf", NameKey = "preset.merge_pdf", TargetFormat = "pdf",
            Pdf = { MergeIntoSingle = true }, Output = { FileNamePattern = "{name}_merged" },
        },
        new()
        {
            Id = "searchable-pdf", NameKey = "preset.searchable_pdf", TargetFormat = "pdf",
            Pdf = { Ocr = true }, Output = { FileNamePattern = "{name}_searchable" },
        },
    ];

    /// <summary>
    /// The donut of each kind of file, and of a selection that mixes them. "Word" on Word files is for DOC, "Excel" on
    /// workbooks for XLS: a file already in the format greys its slice out.
    /// </summary>
    public static List<ToolbarProfile> CreateProfiles() =>
    [
        new()
        {
            Id = "pdf", NameKey = "profile.pdf", Extensions = ExtensionsOf(FormatCategory.Pdf),
            PresetIds = ["to-docx", "to-xlsx", "searchable-pdf", "merge-pdf"],
        },
        new()
        {
            Id = "office", NameKey = "profile.office", Extensions = ExtensionsOf(FormatCategory.Document),
            PresetIds = ["to-pdf", "to-docx", "merge-pdf"],
        },
        new()
        {
            Id = "spreadsheets", NameKey = "profile.spreadsheets", Extensions = ExtensionsOf(FormatCategory.Spreadsheet),
            PresetIds = ["to-pdf", "to-xlsx", "merge-pdf"],
        },
        new()
        {
            Id = "images", NameKey = "profile.images", Extensions = ExtensionsOf(FormatCategory.Image),
            PresetIds = ["to-pdf", "to-docx", "to-xlsx", "searchable-pdf", "merge-pdf"],
        },
        new() { Id = "mixed", NameKey = "profile.mixed", IsFallback = true, PresetIds = ["to-pdf", "merge-pdf"] },
    ];

    /// <summary>Every file extension of the formats in <paramref name="category"/>.</summary>
    public static List<string> ExtensionsOf(FormatCategory category) =>
        FormatRegistry.Known.Where(f => f.Category == category)
            .SelectMany(f => f.Extensions)
            .Where(e => e.Length > 0)
            .ToList();
}
