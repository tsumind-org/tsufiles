// Trusted places offered for fonts a document references but the computer doesn't have. TsuFiles never downloads an
// arbitrary search result: open/free families go to Google Fonts, and proprietary Microsoft families to Microsoft's
// own typography pages, where the user can see how they are licensed and supplied. Every link is a fixed page: a family
// name comes from the user's document, so it never goes into the address (bộ quy ước ADR-0008 mục 2.2 - no user data in
// a URL); the user searches Google Fonts for it themselves.

namespace TsuFiles.App.Services;

public static class FontSources
{
    private static readonly IReadOnlyDictionary<string, string> Microsoft =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Arial"] = "arial",
            ["Calibri"] = "calibri",
            ["Calibri Light"] = "calibri",
            ["Cambria"] = "cambria",
            ["Cambria Math"] = "cambria-math",
            ["Courier New"] = "courier-new",
            ["Tahoma"] = "tahoma",
            ["Times New Roman"] = "times-new-roman",
        };

    private static readonly IReadOnlyDictionary<string, string> OtherOfficial =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Helvetica Neue"] = "https://support.apple.com/en-us/108939",
            ["Lohit Devanagari"] = "https://github.com/pravins/lohit",
        };

    private static readonly HashSet<string> NoPublicFontPage = new(StringComparer.OrdinalIgnoreCase)
    {
        "맑은 고딕", "Malgun Gothic", "함초롬바탕", "HCR Batang", "함초롬돋움", "HCR Dotum",
        "MS Mincho", "MS Gothic", "MS PMincho", "MS PGothic", "Yu Mincho", "Yu Gothic",
        "Wingdings", "Wingdings 2", "Wingdings 3", "Webdings", "Symbol", "OpenSymbol",
    };

    public static Uri? Url(string family) => NoPublicFontPage.Contains(family) ? null
        : Microsoft.TryGetValue(family, out var page)
        ? new Uri("https://learn.microsoft.com/en-us/typography/font-list/" + page)
        : OtherOfficial.TryGetValue(family, out var official) ? new Uri(official)
        : GoogleFonts;

    /// <summary>Google Fonts' front page, without the family in the address.</summary>
    public static readonly Uri GoogleFonts = new("https://fonts.google.com/");
}
