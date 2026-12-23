using System.Reflection;

namespace TsuFiles.Setup;

/// <summary>Facts about this Setup program.</summary>
public static class SetupInfo
{
    /// <summary>
    /// The product website, shown in "Apps &amp; features" (URLInfoAbout). Pages, not the GitHub repository: PRODUCT_POLICY 3.10,
    /// ADR-0036, phiếu HD-0220. The app keeps the same addresses in ForkDefaults (test SetupStartTests keeps them equal).
    /// </summary>
    public const string WebsiteUrl = "https://files.tsumind.com";

    /// <summary>The download page (URLUpdateInfo; the "download it again" messages name it).</summary>
    public const string DownloadPageUrl = WebsiteUrl + "/download/";

    /// <summary>The bug report and feedback page (HelpLink).</summary>
    public const string FeedbackPageUrl = WebsiteUrl + "/feedback/";

    /// <summary>The version this Setup program was built as (the payload says which TsuFiles it installs).</summary>
    public static string Version =>
        typeof(SetupInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "0.0.0";
}
