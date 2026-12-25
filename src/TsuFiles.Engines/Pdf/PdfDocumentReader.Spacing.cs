// Where Word sets a line, and which of Word's two ways of breaking justified lines a PDF was made with (TG7).
//
// Space between paragraphs is what is left of the distance between two baselines after Word's own line height. Measured
// from the letters' boxes with one line distance for all, a heading set tighter than the body grew by a few points at
// every line, and a page that was full in the PDF ran onto a second one. Here every edge is counted from the baseline:
// a line reaches Descent below it, and the rest of its height above it.
//
// Word 2013 and later squeeze the spaces of a justified line a little when one more word fits then; documents in the
// layout of older versions (compatibility mode, many offices' templates) never do. A PDF shows which it was: with 14 pt
// Times, a squeezed line is points narrower than its words with full spaces. The other way round every second paragraph
// breaks elsewhere, so the document is written for the layout it was made with.

using System.Text;
using TsuFiles.Engines.Hwp.Hwpx;

namespace TsuFiles.Engines.Pdf;

internal sealed partial class PdfDocumentReader
{
    /// <summary>How far a line of text reaches below its baseline, relative to its size (Times New Roman, Arial).</summary>
    private const double Descent = 0.22;

    /// <summary>What a picture's own line adds under it, points.</summary>
    private const double PictureFoot = 2.5;

    private static bool IsRecognized(Item? item) => item is { Lines.Count: > 0 } && item.Lines[0].First.Recognized;

    /// <summary>
    /// The height Word gives the lines of <paramref name="item"/>, points; <c>Fixed</c>: set exactly, tighter than the font's
    /// own height. A single line has no distance of its own: the page's usual one (<paramref name="lineRatio"/>), or less
    /// where the line above it is nearer.
    /// </summary>
    private static (double Height, bool Fixed) LineHeightOf(Item item, Item? previous, double lineRatio)
    {
        var size = item.Size;
        var natural = LineHeight * size;
        if (item.Lines.Count >= 2)
        {
            var pitch = Pitch(item);
            return FixedPitch(item, pitch, size) is { } exact ? (exact, true) : (Math.Clamp(pitch, natural, size * 3), false);
        }
        if (previous is null || previous.Lines.Count == 0)
            return (natural, false);
        var distance = BoxBottom(previous, lineRatio) - (item.Lines[0].Baseline - Descent * size);
        if (distance >= size && distance < natural - 0.3 && item.Lines[0].Words.All(w => w.Size <= size + 0.6))
            return (distance, true);
        return (Math.Clamp(distance, natural, Math.Max(natural, size * lineRatio)), false);
    }

    /// <summary>The top of the space Word needs for an item that starts a page or a cell (y up).</summary>
    private static double BoxTop(Item item, double lineRatio)
    {
        if (item.Table is { Layout: true } table)
            return RowTops(table, lineRatio)[0];
        return item.Lines.Count == 0 ? item.Top : item.Lines[0].Baseline - Descent * item.Size + LineHeightOf(item, null, lineRatio).Height;
    }

    private static double BoxBottom(Item item, double lineRatio)
    {
        if (item.IsPicture)
            return item.Bottom - PictureFoot;
        if (item.Table is { Layout: true } table)
            return RowTops(table, lineRatio)[^1];
        return item.Lines.Count == 0 ? item.Bottom : item.Lines[^1].Baseline - Descent * item.Lines[^1].MainSize;
    }

    /// <summary>
    /// The tops of the rows of a table without rules, and the foot of the last one: each row starts where the highest of its
    /// cells needs it to.
    /// </summary>
    private static double[] RowTops(RuledTable table, double lineRatio)
    {
        var tops = table.Rows.ToArray();
        for (var row = 0; row < tops.Length - 1; row++)
        {
            var contents = table.Cells.Where(c => c.Row == row).Select(CellItems).Where(i => i.Count > 0).ToList();
            if (contents.Count == 0)
                continue;
            tops[row] = contents.Max(items => BoxTop(items[0], lineRatio));
            if (row == tops.Length - 2)
            {
                tops[row + 1] = contents.Min(items => items.Min(i => BoxBottom(i, lineRatio)));
                // The rule under the motto takes its own place in the last row.
                if (table.Separators.Count > 0)
                    tops[row + 1] = Math.Min(tops[row + 1], table.Separators.Min(s => s.Rule.Position - s.Rule.Thickness));
            }
        }
        return tops;
    }

    /// <summary>Text and pictures of a cell of a table without rules, from top to bottom.</summary>
    private static List<Item> CellItems(RuledCell cell) =>
        (cell.Words.Count > 0 ? TextItems(cell.Words, joinRows: true) : []).Concat(cell.Pictures).OrderByDescending(i => i.Top).ThenBy(i => i.Left).ToList();

    /// <summary>Space above <paramref name="item"/> besides what its own line takes, points; 0 beside or above the item before it.</summary>
    private static double Room(Item item, Item previous, double lineRatio)
    {
        if (previous.Bottom <= item.Top - 1 || previous.Right <= item.Left || previous.Left >= item.Right)
            return 0;
        var top = item.Lines.Count == 0 ? BoxTop(item, lineRatio)
            : item.Lines[0].Baseline - Descent * item.Size + LineHeightOf(item, previous, lineRatio).Height;
        return BoxBottom(previous, lineRatio) - top;
    }

    /// <summary>
    /// Keeps the distance between a table and what stands above it: as space after the paragraph, or as a small paragraph
    /// between two tables (Word would join them).
    /// </summary>
    private static void SpaceAboveTable(List<HBlock> blocks, int first, Item item, Item? previous, double lineRatio)
    {
        if (previous is null || blocks.Count == first || IsRecognized(previous) || HasRecognized(item.Table!))
            return;
        var room = Room(item, previous, lineRatio);
        if (previous.RuleBelow is { } rule)
            room -= RuleDrop(previous, rule) + rule.Thickness;
        switch (blocks[^1])
        {
            case HParagraph paragraph when room > 1:
                paragraph.Format = paragraph.Format with { After = Hwp(Math.Min(room, MaxSpace)) };
                break;
            case HTable:
                blocks.Add(new HParagraph
                {
                    Format = new HParaFormat(Before: 0, After: 0, LineSpacing: new HLineSpacing(HLineSpacingKind.Fixed, Hwp(Math.Clamp(room, 1, MaxSpace)))),
                    MarkFormat = new HCharFormat(Size: 100),
                });
                break;
        }
    }

    private static bool HasRecognized(RuledTable table) => table.Cells.Any(c => c.Words.Any(w => w.Recognized));

    /// <summary>Most space kept between two blocks (points): the room for a signature and a seal.</summary>
    private const double MaxSpace = 144;

    // ───────────────────────── Justified lines ─────────────────────────

    /// <summary>
    /// Whether the document was laid out without squeezing the spaces of justified lines: enough full lines were measured
    /// (a font that is not installed cannot be), and next to none is narrower than its words with full spaces.
    /// </summary>
    private static bool KeepsSpaces(IEnumerable<Item> items, ExactFonts fonts)
    {
        const int Enough = 8;
        var (lines, squeezed) = (0, 0);
        foreach (var item in items.Where(i => i.Lines.Count >= 2 && !i.RightToLeft && i.JustifyRight is not null))
        {
            foreach (var line in item.Lines.Take(item.Lines.Count - 1))
            {
                if (Math.Abs(line.Right - item.JustifyRight!.Value) > 1.5 || line.Words.Count < 4 || NaturalWidth(line, fonts) is not { } natural)
                    continue;
                lines++;
                // Narrower letters (condensed text) say nothing about the spaces.
                if (line.Right - line.Left - natural.Width < -0.1 * (line.Words.Count - 1) - 0.5 && OnlySpacesSqueezed(item, fonts))
                    squeezed++;
            }
        }
        return lines >= Enough && squeezed * 20 <= lines;
    }

    /// <summary>
    /// The width of <paramref name="line"/> as its fonts set it, with plain spaces, and how many letters it has; null when it
    /// cannot be measured (<see cref="Condensed"/>).
    /// </summary>
    private static (double Width, int Letters)? NaturalWidth(TextLine line, ExactFonts fonts)
    {
        if (line.Tabs.Count > 0 || line.LeaderIndex >= 0 || line.RightToLeft || line.Words.Count == 0)
            return null;
        double width = 0;
        var letters = 0;
        for (var i = 0; i < line.Words.Count; i++)
        {
            var word = line.Words[i];
            if (word.Recognized || Measure(word, fonts) is not { } measured)
                return null;
            if (i > 0 && !word.Glued)
            {
                width += measured.Space;
                letters++;
            }
            width += word.Format.Superscript == true ? word.Right - word.Left : measured.Width;
            letters += measured.Letters;
        }
        return (width, letters);
    }

    private static (double Width, double Space, int Letters)? Measure(TextWord word, ExactFonts fonts)
    {
        if (fonts.Get(word.Format.Font ?? FallbackFont, word.Format.Bold == true, word.Format.Italic == true) is not { } measure)
            return null;
        var size = (word.Format.Size ?? 1000) / 100.0;
        var text = word.Text.Normalize(NormalizationForm.FormC);
        return (measure.Width(text, size), measure.Width(" ", size), new System.Globalization.StringInfo(text).LengthInTextElements);
    }

    /// <summary>
    /// Whether only the spaces of <paramref name="item"/> are narrower than usual, not its letters: a word's lack of width
    /// does not grow with its length. Word squeezes the spaces of such a line again by itself.
    /// </summary>
    private static bool OnlySpacesSqueezed(Item item, ExactFonts fonts)
    {
        var words = item.Lines.SelectMany(l => l.Words).Where(w => w.Format.Superscript != true)
            .Select(w => (Word: w, Natural: Measure(w, fonts))).Where(w => w.Natural is { Letters: > 0 })
            .Select(w => (X: (double)w.Natural!.Value.Letters, Y: w.Word.Right - w.Word.Left - w.Natural.Value.Width)).ToList();
        if (words.Count < 6)
            return false;
        var (meanX, meanY) = (words.Average(w => w.X), words.Average(w => w.Y));
        var spread = words.Sum(w => (w.X - meanX) * (w.X - meanX));
        return spread > 0 && words.Sum(w => (w.X - meanX) * (w.Y - meanY)) / spread > -MinCondense * item.Size;
    }
}
