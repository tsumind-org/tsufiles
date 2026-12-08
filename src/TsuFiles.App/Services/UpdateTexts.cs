// Labels for the update buttons and status lines, shared by the sidebar, the tray, Settings > General and the notice.

using TsuFiles.Core.Localization;

namespace TsuFiles.App.Services;

public static class UpdateTexts
{
    /// <summary>Button text: "Update" in an installed copy (Setup or a package manager installs it), "Download" in a portable one.</summary>
    public static string ButtonKey => UpdateService.UpdatesItself ? "update.install" : "update.download";

    /// <summary>What the update button does, for the notice and tooltips.</summary>
    public static string HowKey => UpdateService.PackageInstall is not null ? "update.notice_text_package"
        : UpdateService.IsInstalled ? "update.notice_text" : "update.notice_text_portable";

    /// <summary>
    /// Short label for the sidebar button and the tray menu ("Update to 1.4.0", "Downloading… 42%"). The download has a
    /// key of its own, without the article of the full sentence that <see cref="Status"/> shows.
    /// </summary>
    public static string Short(UpdateService updates, ILocalizer loc) => updates.Step switch
    {
        UpdateStep.Downloading => loc.Format("update.downloading_short", updates.DownloadPercent),
        UpdateStep.Installing => loc["update.installing_short"],
        _ => updates.LatestVersion is { } latest ? loc.Format("update.sidebar", latest) : "",
    };

    /// <summary>A sentence about the update in progress, or null when nothing is going on.</summary>
    public static string? Status(UpdateService updates, ILocalizer loc) => updates.Step switch
    {
        UpdateStep.Downloading => loc.Format("update.downloading", updates.DownloadPercent),
        UpdateStep.Installing => updates.Package is { } package ? loc.Format("update.installing_package", package.ManagerName) : loc["update.installing"],
        UpdateStep.Failed => FailureText(updates, loc),
        UpdateStep.Cancelled => loc["update.cancelled"],
        _ => null,
    };

    /// <summary>The one sentence for a failed update (APP_INTEGRITY.md 2.7 bước 5), by where it stopped.</summary>
    public static string FailureKey(UpdateFailure failure) => $"update.failure.{failure}";

    /// <summary>
    /// The sentence of <see cref="FailureKey"/>; "Pending" names the package manager whose repository is behind, "Manual" the
    /// command to run.
    /// </summary>
    public static string FailureText(UpdateService updates, ILocalizer loc) => updates.Failure switch
    {
        UpdateFailure.Pending => loc.Format("update.failure.Pending", updates.Package?.ManagerName ?? "winget"),
        UpdateFailure.Manual => loc.Format("update.failure.Manual", updates.Package?.Command ?? ""),
        _ => loc[FailureKey(updates.Failure)],
    };

    /// <summary>
    /// What the update changes in the app's language, one "• " line per change, newest version first (at most
    /// <paramref name="max"/> lines); empty when the releases say nothing.
    /// </summary>
    public static string Changes(UpdateService updates, ILocalizer loc, int max = 6)
    {
        var lines = updates.Notes.SelectMany(n => n.In(loc.Language)).Distinct().ToList();
        var shown = lines.Take(max).Select(l => "• " + l).ToList();
        if (lines.Count > max)
            shown.Add(loc.Format("update.more_changes", lines.Count - max));
        return string.Join(Environment.NewLine, shown);
    }

    /// <summary>True for property changes that alter the texts above.</summary>
    public static bool Affects(string? propertyName) =>
        propertyName is nameof(UpdateService.LatestVersion) or nameof(UpdateService.Step) or nameof(UpdateService.DownloadPercent)
            or nameof(UpdateService.Notes) or nameof(UpdateService.Failure);
}
