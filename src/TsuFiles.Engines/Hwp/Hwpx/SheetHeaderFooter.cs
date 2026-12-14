// Excel page headers and footers (Page Layout → Header/Footer) on the printed page: a paragraph aligned left, centre
// or right when the code has one part, else a row of borderless cells for the left, centre and right parts.
//
// Excel keeps them as a code string: &L, &C and &R start the left, centre and right part; &P is the page number,
// &N the number of pages, &D / &T the date and time of printing, &A the sheet name, && an ampersand; &B, &I, &U
// switch bold, italic, underline, &nn sets the font size, &KRRGGBB the colour. The font (&"Name,Style"), pictures
// (&G), strikeout and the like are left out, and so are &F / &Z (file name and folder): the converter may only see a
// copy in a work folder, and a wrong name on every page is worse than none.

using System.Globalization;

namespace TsuFiles.Engines.Hwp.Hwpx;

internal static class SheetHeaderFooter
{
    /// <summary>Excel's header and footer font size when the code sets none (the Normal style's 11 pt).</summary>
    private const double DefaultSize = 11;

    /// <summary>The longest code read: Excel allows 255 characters.</summary>
    private const int MaxLength = 1024;

    /// <summary>
    /// The block for a header or footer code, or null when it prints nothing. <paramref name="fontScale"/> shrinks it
    /// with the sheet, as Excel's "Scale with document" does; <paramref name="font"/> is the sheet's text font.
    /// </summary>
    public static HBlock? Block(string? code, string sheetName, string? font, double fontScale, int textWidth, DateTime now)
    {
        if (string.IsNullOrEmpty(code))
            return null;
        if (code.Length > MaxLength)
            code = code[..MaxLength];

        var parts = new[] { new List<HInline>(), new List<HInline>(), new List<HInline>() };
        var part = 1; // Excel's text before any &L / &C / &R is centred
        bool bold = false, italic = false, underline = false;
        double size = DefaultSize;
        string? color = null;
        var text = new System.Text.StringBuilder();

        HCharFormat Format(string forText)
        {
            var (latin, eastAsian) = SheetDocument.Fonts(font, forText);
            return new HCharFormat(Bold: bold ? true : null, Italic: italic ? true : null, Underline: underline ? true : null,
                Size: (int)Math.Round(size * 100 * fontScale), Font: latin, EastAsianFont: eastAsian, Color: color);
        }
        void Flush()
        {
            if (text.Length == 0)
                return;
            var value = text.ToString();
            parts[part].Add(new HText(value, Format(value)));
            text.Clear();
        }

        for (var i = 0; i < code.Length; i++)
        {
            var ch = code[i];
            if (ch != '&' || i + 1 >= code.Length)
            {
                text.Append(ch is '\r' or '\n' ? ' ' : ch);
                continue;
            }
            var next = code[++i];
            switch (char.ToUpperInvariant(next))
            {
                case '&':
                    text.Append('&');
                    break;
                case 'L' or 'C' or 'R':
                    Flush();
                    part = char.ToUpperInvariant(next) switch { 'L' => 0, 'C' => 1, _ => 2 };
                    break;
                case 'P' or 'N':
                    Flush();
                    parts[part].Add(new HField(char.ToUpperInvariant(next) == 'P' ? HFieldKind.PageNumber : HFieldKind.TotalPages, Format("1")));
                    // &P+2 / &P-1: an offset Excel adds to the number; not kept.
                    if (i + 1 < code.Length && code[i + 1] is '+' or '-')
                    {
                        i++;
                        while (i + 1 < code.Length && char.IsAsciiDigit(code[i + 1]))
                            i++;
                    }
                    break;
                case 'D':
                    text.Append(now.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture));
                    break;
                case 'T':
                    text.Append(now.ToString("HH:mm", CultureInfo.InvariantCulture));
                    break;
                case 'A':
                    text.Append(sheetName);
                    break;
                case 'B' or 'I' or 'U':
                    Flush();
                    switch (char.ToUpperInvariant(next))
                    {
                        case 'B': bold = !bold; break;
                        case 'I': italic = !italic; break;
                        default: underline = !underline; break;
                    }
                    break;
                case '"':
                    // &"Font,Style": the font is not kept, the style's bold and italic are.
                    Flush();
                    var end = code.IndexOf('"', i + 1);
                    var spec = end < 0 ? code[(i + 1)..] : code[(i + 1)..end];
                    var style = spec.Contains(',', StringComparison.Ordinal) ? spec[(spec.IndexOf(',', StringComparison.Ordinal) + 1)..] : "";
                    bold = style.Contains("Bold", StringComparison.OrdinalIgnoreCase);
                    italic = style.Contains("Italic", StringComparison.OrdinalIgnoreCase);
                    i = end < 0 ? code.Length : end;
                    break;
                case 'K':
                    // &KRRGGBB, or a theme colour &KttStint (&K01+000): six characters either way.
                    Flush();
                    if (i + 6 < code.Length)
                    {
                        var value = code.Substring(i + 1, 6);
                        color = value.All(char.IsAsciiHexDigit) ? "#" + value.ToUpperInvariant() : null;
                        i += 6;
                    }
                    else
                        i = code.Length;
                    break;
                default:
                    if (char.IsAsciiDigit(next))
                    {
                        Flush();
                        var start = i;
                        while (i + 1 < code.Length && char.IsAsciiDigit(code[i + 1]) && i - start < 2)
                            i++;
                        if (int.TryParse(code.AsSpan(start, i - start + 1), CultureInfo.InvariantCulture, out var points) && points is >= 1 and <= 409)
                            size = points;
                    }
                    // &F, &Z, &G, &S, &X, &Y, &E, &O, &H and unknown codes print nothing.
                    break;
            }
        }
        Flush();
        if (parts.All(p => p.Count == 0 || p.All(i => i is HText t && string.IsNullOrWhiteSpace(t.Text))))
            return null;

        // One part: a paragraph aligned like it. Several: a table of three borderless cells, as rhwp puts the text after a
        // right or centre tab in the wrong place once it holds letters beyond Latin-1 ("Xã Núi Cấm" drew "ấm" first).
        HParagraph Aligned(int index, HAlign align)
        {
            var paragraph = new HParagraph { Format = new HParaFormat(Align: align), MarkFormat = Format("") };
            paragraph.Inlines.AddRange(parts[index]);
            return paragraph;
        }
        HAlign[] aligns = [HAlign.Left, HAlign.Center, HAlign.Right];
        var used = Enumerable.Range(0, 3).Where(p => parts[p].Count > 0).ToList();
        if (used.Count == 1)
            return Aligned(used[0], aligns[used[0]]);

        // With a centre part the sides are equal, so it stays centred on the page. Without one the left and right
        // parts share the width by their length, as Excel lets a long left part run past the middle.
        int[] widths;
        if (parts[1].Count > 0)
        {
            var third = textWidth / 3;
            widths = [third, textWidth - 2 * third, third];
        }
        else
        {
            var left = Math.Max(1, Length(parts[0]));
            var share = Math.Clamp((double)left / (left + Math.Max(1, Length(parts[2]))), 0.2, 0.8);
            widths = [(int)(textWidth * share), textWidth - (int)(textWidth * share)];
        }
        var cells = widths.Length == 3 ? [0, 1, 2] : new[] { 0, 2 };
        var table = new HTable
        {
            ColumnCount = widths.Length,
            ColumnWidths = widths,
            CellMargin = new HInsets(0, 0, 0, 0),
            Borders = HBorders.Empty,
        };
        var row = new HRow();
        foreach (var p in cells)
        {
            var cell = new HCell { Borders = HBorders.Empty, CellMargin = new HInsets(0, 0, 0, 0) };
            cell.Blocks.Add(Aligned(p, aligns[p]));
            row.Cells.Add(cell);
        }
        table.Rows.Add(row);
        return table;

        // A field counts as a few digits.
        static int Length(List<HInline> inlines) => inlines.Sum(i => i switch { HText t => t.Text.Length, HField => 3, _ => 0 });
    }
}
