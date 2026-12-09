// The translation files TsuFiles ships (Assets/i18n/<code>.json): Vietnamese, and the upstream English kept as the fallback of
// missing strings (phiếu TG1 26/11/2026; ADR-0021: the product speaks Vietnamese only, nobody picks a language any more).
// The installer (src/TsuFiles.Setup) links this file.

namespace TsuFiles.App.Services;

internal static class AppLanguages
{
    /// <summary>Code → native name.</summary>
    public static readonly IReadOnlyList<(string Code, string NativeName)> All =
    [
        ("vi", "Tiếng Việt"),
        ("en", "English"),
    ];

    /// <summary>
    /// The language for anything that is not an explicit shipped code ("auto", a culture name, a language earlier versions
    /// shipped): always Vietnamese (ADR-0021: the OS language is not asked).
    /// </summary>
    public const string Default = TsuFiles.Core.ForkDefaults.DefaultLanguage;
}
