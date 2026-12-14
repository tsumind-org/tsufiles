// The natural (single) line height of fonts as a percentage of the font size, which is what 한글's percentage line
// spacing counts in: Word's single line spacing and the lines of an Excel cell are that high.

namespace TsuFiles.Engines.Hwp.Hwpx;

internal static class FontLineHeights
{
    /// <summary>
    /// 한글 line spacing is a percentage of the font size, Word's "multiple" of the font's natural line height
    /// (about 1.3 em for the fonts Korean documents use). Word "single" therefore corresponds to about 130%. Excel's
    /// lines in a cell are as high as Word's single lines of the same font.
    /// </summary>
    public const double Default = 130;

    /// <summary>
    /// Word's single line height (ascent, descent and line gap, percent of the font size) of the common Latin fonts, whose
    /// lines are lower than 130%: a page of Calibri came out 6% too tall (#510). Their metric-compatible substitutes
    /// (Carlito, Caladea, Liberation) have the same heights. Other fonts keep <see cref="Default"/>.
    /// </summary>
    private static readonly Dictionary<string, double> SingleLineHeights = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Aptos"] = 122.1,
        ["Aptos Display"] = 122.1,
        ["Arial"] = 115,
        ["Book Antiqua"] = 124.3,
        ["Calibri"] = 122.1,
        ["Calibri Light"] = 122.1,
        ["Cambria"] = 117.2,
        ["Candara"] = 122.1,
        ["Caladea"] = 117.2,
        ["Carlito"] = 122.1,
        ["Century Gothic"] = 122.6,
        ["Consolas"] = 117.1,
        ["Constantia"] = 122.1,
        ["Corbel"] = 122.1,
        ["Courier New"] = 113.3,
        ["Garamond"] = 112.5,
        ["Georgia"] = 113.6,
        ["Liberation Mono"] = 113.3,
        ["Liberation Sans"] = 115,
        ["Liberation Serif"] = 115,
        ["Tahoma"] = 120.7,
        ["Times New Roman"] = 115,
        ["Trebuchet MS"] = 116.1,
        ["Verdana"] = 121.5,
    };

    /// <summary>The single line height of <paramref name="font"/> (percent of its size); <see cref="Default"/> when unknown.</summary>
    public static double Percent(string? font) =>
        font is not null && SingleLineHeights.TryGetValue(font, out var height) ? height : Default;
}
