// "Request this format": a file type TsuFiles can't read opens the "Đề xuất định dạng" part of the feedback page on the
// product website (HD-0220: no GitHub issue form any more). TsuFiles shows the extension in its own notice and the user
// writes it in the mail. Nothing from the user's files goes into the address, not even the extension (bộ quy ước
// ADR-0008 mục 2.2).

using TsuFiles.Core.Formats;

namespace TsuFiles.App.Services;

public static class FormatRequest
{
    /// <summary>Extensions shown in one request at most; the rest of a big mixed drop is left out.</summary>
    private const int MaxExtensions = 3;

    /// <summary>
    /// The extensions (".ncm") of <paramref name="paths"/> that TsuFiles doesn't know, lower-case and each once. Folders
    /// and files without an extension have nothing to request.
    /// </summary>
    public static IReadOnlyList<string> UnknownExtensions(IEnumerable<string> paths) =>
        paths.Where(p => FormatRegistry.Detect(p) is null && !Directory.Exists(p))
            .Select(p => FormatRegistry.ExtensionOf(p).ToLowerInvariant())
            .Where(e => e.Length > 0)
            .Distinct()
            .Take(MaxExtensions)
            .Select(e => "." + e)
            .ToList();

    /// <summary>".ncm" or ".ncm, .qmc".</summary>
    public static string Label(IReadOnlyList<string> extensions) => string.Join(", ", extensions);

    /// <summary>The "Đề xuất định dạng" part of the feedback page, without the extensions (they are shown by TsuFiles).</summary>
    public static Uri Url(IReadOnlyList<string> extensions) => new(UpdateService.FeedbackUrl + "#dinh-dang");
}
