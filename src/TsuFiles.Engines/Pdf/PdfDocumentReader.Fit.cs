// Keeping the PDF's lines in the flowing layout of PDF → DOCX (TG6).
//
// Administrative documents are often typed with condensed letter spacing (Word's "Condensed by 0.2 pt") so that a
// line keeps its last word. Read as plain paragraphs, the text took its font's natural width: lines broke a word
// earlier than in the PDF, and the drift added up to an extra page. A paragraph whose lines are narrower in the PDF
// than the font sets them gets that much less letter spacing.
//
// The short rules under the national motto, under the issuing body's name and under a title are drawn on the page,
// not part of any table: the flowing layout left them out. A rule centred under a line becomes a paragraph of its own
// with a bottom border as wide and as far in as the rule; a rule whose ends meet the ends of words underlines them.

using System.Globalization;
using System.Text;
using TsuFiles.Engines.Hwp.Hwpx;
using UglyToad.PdfPig.Graphics;

namespace TsuFiles.Engines.Pdf;

internal sealed partial class PdfDocumentReader
{
    /// <summary>Most a paragraph is condensed, as a share of its font size (Word's dialog allows far more; PDFs rarely do).</summary>
    private const double MaxCondense = 0.1;

    /// <summary>Less than this share of the font size is the measuring's own error (kerning, rounding), not condensed text.</summary>
    private const double MinCondense = 0.004;

    /// <summary>
    /// Letter spacing (1/100 pt, negative) that sets every line of <paramref name="item"/> no wider than in the PDF,
    /// or null when the lines fit as they are or cannot be measured: a font that is not installed, tabbed rows,
    /// table-of-contents entries, right-to-left text, recognized words (their boxes are Tesseract's, not a font's).
    /// </summary>
    private static int? Condensed(Item item, ExactFonts fonts)
    {
        double? tightest = null;
        foreach (var line in item.Lines)
        {
            if (line.Tabs.Count > 0 || line.LeaderIndex >= 0 || line.RightToLeft || line.Words.Count == 0)
                return null;
            double natural = 0;
            var letters = 0;
            for (var i = 0; i < line.Words.Count; i++)
            {
                var word = line.Words[i];
                if (word.Recognized)
                    return null;
                var format = word.Format;
                var measure = fonts.Get(format.Font ?? FallbackFont, format.Bold == true, format.Italic == true);
                if (measure is null)
                    return null;
                var size = (format.Size ?? 1000) / 100.0;
                var text = word.Text.Normalize(NormalizationForm.FormC);
                if (i > 0)
                {
                    natural += measure.Width(" ", size);
                    letters++;
                }
                natural += measure.Width(text, size);
                letters += new StringInfo(text).LengthInTextElements;
            }
            // Word adds the spacing after every letter; the last one's does not change where the line ends.
            var perLetter = (line.Right - line.Left - natural) / Math.Max(1, letters - 1);
            tightest = Math.Min(tightest ?? perLetter, perLetter);
        }
        var fontSize = item.Size;
        if (tightest is not { } tight || tight > -MinCondense * fontSize)
            return null;
        return (int)Math.Round(Math.Max(tight, -MaxCondense * fontSize) * 100);
    }

    /// <summary>Gives every run in <paramref name="inlines"/> (and in its links) <paramref name="tracking"/> letter spacing.</summary>
    private static void Condense(List<HInline> inlines, int tracking)
    {
        for (var i = 0; i < inlines.Count; i++)
        {
            switch (inlines[i])
            {
                case HText text when text.GetType() == typeof(HText):
                    var size = (text.Format.Size ?? 1000) / 100.0;
                    // Tracking for Word; the same in percent of the size for 한글 (HCharFormat.Spacing).
                    inlines[i] = new HText(text.Text, text.Format with
                    {
                        Tracking = tracking,
                        Spacing = (int)Math.Round(tracking / size),
                    });
                    break;
                case HLink link:
                    Condense(link.Content, tracking);
                    break;
            }
        }
    }

    // ───────────────────────── Rules standing alone ─────────────────────────

    /// <summary>A paragraph's rule: <paramref name="Rule"/> right under the line of words <paramref name="Row"/>.</summary>
    private sealed record LoneRule(Rule Rule, List<TextWord> Row);

    /// <summary>Longest rule (points) taken for a paragraph's rule or an underline; longer ones divide the page.</summary>
    private const double MaxLoneRule = 300;

    /// <summary>
    /// The rules of the page outside its ruled <paramref name="tables"/> that stand under a line of <paramref name="words"/>:
    /// those centred under the line are returned, those whose ends meet the ends of words underline those words (their
    /// format is changed in <paramref name="words"/>). Rules through words (strike-through, a chart), dashed rules and
    /// rules touching an upright one (a box, a form) are left alone.
    /// </summary>
    private static List<LoneRule> LoneRules(IEnumerable<PdfPath> paths, List<Rule>? scanRules, List<RuledTable> tables, List<TextWord> words)
    {
        if (words.Count == 0)
            return [];
        var all = PageRules(paths).Rules;
        if (scanRules is { Count: > 0 })
            all = JoinRules(all.Concat(scanRules).ToList());
        var upright = all.Where(r => !r.Horizontal).ToList();
        var result = new List<LoneRule>();
        foreach (var rule in all)
        {
            if (!rule.Horizontal || rule.Dashed || rule.Length < 12 || rule.Length > MaxLoneRule || rule.Thickness > 2.5
                || upright.Any(v => Touch(rule, v))
                || tables.Any(t => rule.Position > t.Bounds.Bottom - 1 && rule.Position < t.Bounds.Top + 1
                                   && rule.Start < t.Bounds.Right + 1 && rule.End > t.Bounds.Left - 1))
                continue;
            var y = rule.Position;
            bool Across(TextWord w) => w.Right > rule.Start && w.Left < rule.End;
            if (words.Any(w => Across(w) && w.Top > y + 0.5 && w.Bottom < y - 1.5))
                continue; // through the words
            var above = words.Where(w => Across(w) && w.Bottom >= y - 1.5 && w.Bottom - y <= 0.8 * w.Size).ToList();
            if (above.Count == 0)
                continue;
            var baseline = above.Min(w => w.Baseline);
            var size = above.Max(w => w.Size);
            var row = words.Where(w => Math.Abs(w.Baseline - baseline) <= 0.3 * size
                                       && w.Right > rule.Start - 4 * size && w.Left < rule.End + 4 * size)
                .OrderBy(w => w.Left).ToList();
            const double Meet = 1.5;
            // Word underlines a tenth of the size under the baseline; a rule further down is a drawn one of its own.
            var underlines = baseline - y <= 0.25 * size;
            if (underlines && row.Any(w => Math.Abs(w.Left - rule.Start) <= Meet) && row.Any(w => Math.Abs(w.Right - rule.End) <= Meet))
            {
                for (var i = 0; i < words.Count; i++)
                {
                    var w = words[i];
                    if (row.Contains(w) && w.Left >= rule.Start - Meet && w.Right <= rule.End + Meet)
                        words[i] = w with { Format = w.Format with { Underline = true } };
                }
                continue;
            }
            // From the start of a word into the last one ("(press here)" with the bracket left out): an underline as well.
            if (underlines && !row[0].Recognized && row.Any(w => Math.Abs(w.Left - rule.Start) <= Meet) && row.Any(w => rule.End > (w.Left + w.Right) / 2 && rule.End <= w.Right + Meet)
                && row[0].Left < rule.Start - Meet)
            {
                for (var i = 0; i < words.Count; i++)
                {
                    var w = words[i];
                    if (row.Contains(w) && w.Left >= rule.Start - Meet && (w.Left + w.Right) / 2 < rule.End)
                        words[i] = w with { Format = w.Format with { Underline = true } };
                }
                continue;
            }
            var (left, right) = (row[0].Left, row[^1].Right);
            var centred = Math.Abs((left + right) / 2 - (rule.Start + rule.End) / 2) <= Math.Max(6, 0.15 * Math.Max(right - left, rule.Length));
            if (centred && rule.Length <= 1.5 * (right - left) + 4 * size)
                result.Add(new LoneRule(rule, row));
        }
        return result;
    }

    /// <summary>Gives a paragraph of <paramref name="items"/> the rule under its last line.</summary>
    private static void AttachRules(List<Item> items, List<LoneRule> rules)
    {
        foreach (var lone in rules)
        {
            var owner = items.FirstOrDefault(i => !i.IsPicture && !i.IsTable && i.Lines.Count > 0 && i.Lines[^1].Words.Any(lone.Row.Contains));
            if (owner is not null && owner.RuleBelow is null)
                owner.RuleBelow = lone.Rule;
        }
    }

    /// <summary>From the bottom of the last line's box (as <see cref="SpaceBefore"/> counts it) down to the rule, points.</summary>
    private static double RuleDrop(Item item, Rule rule)
    {
        var line = item.Lines[^1];
        return Math.Clamp(line.Baseline - 0.25 * line.Size - rule.Position, 1, 3 * line.Size);
    }

    /// <summary>
    /// An empty paragraph as high as the gap between <paramref name="item"/> and <paramref name="rule"/>, with the rule
    /// as its bottom border, indented to the rule's ends.
    /// </summary>
    private static HParagraph RuleParagraph(Item item, Rule rule) => new()
    {
        Format = new HParaFormat(
            Align: HAlign.Left,
            Left: Hwp(item.HangsOut ? rule.Start - item.ContainerLeft : Math.Max(0, rule.Start - item.ContainerLeft)),
            Right: Hwp(Math.Max(0, item.ContainerRight - rule.End)),
            Before: 0,
            After: 0,
            LineSpacing: new HLineSpacing(HLineSpacingKind.Fixed, Hwp(RuleDrop(item, rule))),
            Borders: new HBorders(HBorder.None, HBorder.None, HBorder.None,
                new HBorder(HBorderStyle.Solid, rule.Thickness * 25.4 / 72, rule.Color))),
        MarkFormat = new HCharFormat(Size: 100),
    };

    /// <summary>
    /// Adds <paramref name="block"/>; after a paragraph's rule (<see cref="RuleParagraph"/>) its space above is less by
    /// the rule paragraph's height, which already stands between them.
    /// </summary>
    private static void AddAfterRule(List<HBlock> blocks, HBlock block, Item? previous)
    {
        if (previous?.RuleBelow is { } rule && block is HParagraph paragraph && paragraph.Format.Before is { } before and > 0)
            paragraph.Format = paragraph.Format with { Before = Math.Max(0, before - Hwp(RuleDrop(previous, rule) + rule.Thickness)) };
        blocks.Add(block);
    }

    /// <summary>
    /// Marks paragraphs of a cell (of a table without rules) that stand on a common centre with the one above or below
    /// (<see cref="Item.Centred"/>): "CỘNG HÒA XÃ HỘI CHỦ NGHĨA VIỆT NAM" over "Độc lập - Tự do - Hạnh phúc" are two
    /// paragraphs of one line. Left-aligned with an indent, the motto needed a little more room than the cell had and
    /// broke onto a second line, which pushed the whole page down.
    /// </summary>
    private static void MarkCentredStacks(List<Item> items)
    {
        var text = items.Where(i => !i.IsPicture && !i.IsTable && (i.Lines.Count == 1 || CentredLines(i)) && !ListStart.IsMatch(i.Lines[0].First.Text))
            .OrderByDescending(i => i.Top).ToList();
        for (var i = 0; i + 1 < text.Count; i++)
        {
            var (a, b) = (text[i], text[i + 1]);
            var tolerance = Math.Max(3, 0.03 * Math.Max(a.Width, b.Width));
            if (Math.Abs((a.Left + a.Right) / 2 - (b.Left + b.Right) / 2) <= tolerance
                && Math.Abs(a.Width - b.Width) > Math.Max(2, 0.4 * Math.Min(a.Size, b.Size)))
                a.Centred = b.Centred = true;
        }
    }
}
