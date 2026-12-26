// Page layout analysis for PdfDocumentReader: words → lines (split at column gutters) → paragraphs → reading order.
//
// Reading order handles the usual layouts: one column; two or three columns, with titles, figures or footers that span
// the columns in between. A gutter is a vertical strip that no narrow paragraph crosses while text sits next to it on
// both sides; paragraphs wider than a column (or crossing a gutter) separate the page into bands read one after the
// other, and inside a band the columns are read left to right.

using System.Text.RegularExpressions;

namespace TsuFiles.Engines.Pdf;

internal sealed partial class PdfDocumentReader
{
    /// <summary>Line starts that begin a new paragraph: bullets and "1." / "a)" / "(3)" numbers.</summary>
    private static readonly Regex ListStart = new(
        "^([•◦▪▫●○■□‣⁃∙·\\-–—*]|\\(?\\d{1,3}[.)]|\\(?[a-zA-Z][.)]|[ivxIVX]{1,4}[.)]|[①-⑳]|[가-하][.)])$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    /// <summary>
    /// A word that holds the dot leader of a table-of-contents entry: "Title.........12" is one word for PdfPig. The
    /// title before the dots and the page number after them are optional.
    /// </summary>
    private static readonly Regex LeaderWord = new(
        "^(?<title>.*?)(?<dots>[.…·．]{8,})(?<page>\\d{1,4})?$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled | RegexOptions.Singleline);

    private static readonly Regex PageDigits = new("^\\d{1,4}$", RegexOptions.CultureInvariant | RegexOptions.Compiled);

    /// <summary>
    /// Index of the word of <paramref name="words"/> that is the dot leader of a table-of-contents entry (the line
    /// ends with a page number, in the same word or in the word after the dots), or -1.
    /// </summary>
    private static int FindLeader(List<TextWord> words)
    {
        for (var i = 0; i < words.Count; i++)
        {
            var match = LeaderWord.Match(words[i].Text);
            if (!match.Success)
                continue;
            if (match.Groups["page"].Success || (i == words.Count - 2 && PageDigits.IsMatch(words[^1].Text)))
                return i;
        }
        return -1;
    }

    // ───────────────────────── Lines ─────────────────────────

    /// <summary>
    /// Groups words on a common baseline into lines, top to bottom, and splits a line where the gap between two words
    /// is much wider than a space (a column gutter or a tab stop far away).
    /// </summary>
    private static List<TextLine> Lines(List<TextWord> words)
    {
        var rows = new List<List<TextWord>>();
        foreach (var word in words.OrderByDescending(w => w.Baseline).ThenBy(w => w.Left))
        {
            // Words belong to a recent row whose baseline is close; smaller superscripts sit a little higher.
            List<TextWord>? row = null;
            for (var r = rows.Count - 1; r >= Math.Max(0, rows.Count - 3) && row is null; r--)
            {
                var first = rows[r][0];
                var tolerance = 0.5 * Math.Min(first.Size, word.Size);
                if (Math.Abs(first.Baseline - word.Baseline) <= tolerance || (word.Bottom < first.Top && word.Top > first.Baseline && word.Size < first.Size * 0.8))
                    row = rows[r];
            }
            if (row is null)
                rows.Add(row = []);
            row.Add(word);
        }

        // A space is about a quarter of the font size; the median gap between words of a line tells the page's spacing.
        var gaps = new List<double>();
        foreach (var row in rows)
        {
            row.Sort((a, b) => a.Left.CompareTo(b.Left));
            for (var i = 1; i < row.Count; i++)
                gaps.Add(row[i].Left - row[i - 1].Right);
        }
        var space = gaps.Count > 0 ? Math.Max(0.5, Median(gaps.Where(g => g > 0))) : 3;

        // Where each row is split: (row, index of the word after the gap).
        var splits = new HashSet<(int Row, int Word)>();
        double Gap(int r, int i) => rows[r][i].Left - rows[r][i - 1].Right;
        double Em(int r, int i) => Math.Min(rows[r][i].Size, rows[r][i - 1].Size);
        for (var r = 0; r < rows.Count; r++)
        {
            for (var i = 1; i < rows[r].Count; i++)
            {
                if (Gap(r, i) > Math.Max(5 * space, 1.5 * Em(r, i)) || (Gap(r, i) >= 0.5 * Em(r, i) && StartsMotto(rows[r], i)))
                    splits.Add((r, i));
            }
        }
        // A narrower gap over or under such a gap is the same one: two captions side by side, one a word longer.
        foreach (var (r, i) in splits.ToList())
        {
            foreach (var other in new[] { r - 1, r + 1 }.Where(o => o >= 0 && o < rows.Count))
            {
                for (var j = 1; j < rows[other].Count; j++)
                {
                    var shared = Math.Min(rows[r][i].Left, rows[other][j].Left) - Math.Max(rows[r][i - 1].Right, rows[other][j - 1].Right);
                    if (Gap(other, j) >= Math.Max(4 * space, 1.2 * Em(other, j)) && shared >= 0.8 * Gap(other, j)
                        && Math.Abs(rows[r][0].Baseline - rows[other][0].Baseline) <= 2 * Em(other, j))
                        splits.Add((other, j));
                }
            }
        }

        var lines = new List<TextLine>();
        for (var r = 0; r < rows.Count; r++)
        {
            var row = rows[r];
            var current = new List<TextWord> { row[0] };
            for (var i = 1; i < row.Count; i++)
            {
                if (splits.Contains((r, i)))
                {
                    lines.Add(new TextLine(current, r));
                    current = [];
                }
                current.Add(row[i]);
            }
            lines.Add(new TextLine(current, r));
        }
        return lines;
    }

    /// <summary>Text with its marks joined to their letters; as it is where a broken font gave half a character.</summary>
    private static string Composed(string text)
    {
        try
        {
            return text.Normalize(System.Text.NormalizationForm.FormC);
        }
        catch (ArgumentException)
        {
            return text;
        }
    }

    /// <summary>
    /// The national motto starts at word <paramref name="index"/> of a row: the heading of an administrative document has it
    /// beside the issuing body's name, which may be long enough to leave little more than a space between them.
    /// </summary>
    private static bool StartsMotto(List<TextWord> row, int index)
    {
        if (index + 3 >= row.Count)
            return false;
        var text = Composed(string.Join(' ', row.Skip(index).Take(4).Select(w => w.Text)));
        return text is "CỘNG HÒA XÃ HỘI" or "CỘNG HOÀ XÃ HỘI";
    }

    /// <summary>
    /// Joins the parts of a split row again, with a tab between them, where no column gutter lies between the parts
    /// and the gap is a tab: after a list number ("1."), wider than a column gutter with a ragged line end (6 em), or
    /// at the same place as a tab in a row right above or below (the value column of a form, whatever the label's
    /// length). "1.  RFP Published   08/14/2026" stays one row instead of three paragraphs. Null when no row changes.
    /// </summary>
    private static List<TextLine>? JoinTabbedRows(List<TextLine> lines, List<Item> items)
    {
        var rows = lines.GroupBy(l => l.Row).Select(g => g.ToList()).ToList();
        if (items.Count == 0 || rows.All(r => r.Count == 1))
            return null;
        var (areaLeft, areaRight) = (items.Min(i => i.Left), items.Max(i => i.Right));
        var gutters = Gutters(items, areaLeft, areaRight);

        // A row in the middle of the text with blanks left in it ("(Kèm theo Công văn số        /TTCĐSAG-HTNTS ngày     tháng
        // 11 năm 2026", the number and the day filled in when it is signed) is one centred line: its parts as tabbed text
        // lost the centring and took a line more (TG6). It is joined again with the blanks as spaces, as in a cell.
        var centred = new HashSet<int>();
        foreach (var row in rows.Where(r => r.Count > 1))
        {
            var (left, right) = (row[0].Left, row[^1].Right);
            var width = areaRight - areaLeft;
            var acrossGutter = Enumerable.Range(1, row.Count - 1)
                .Any(p => gutters.Any(g => g.Start >= row[p - 1].Right - 2 && g.End <= row[p].Left + 2));
            if (!acrossGutter && left - areaLeft > 0.04 * width
                && Math.Abs((left + right) / 2 - (areaLeft + areaRight) / 2) <= Math.Max(6, 0.03 * width))
                centred.Add(row[0].Row);
        }

        // Gaps that may be tabs: (row, index of the part after the gap, where that part starts).
        var candidates = new List<(int Row, int Part, double X)>();
        var tabs = new HashSet<(int Row, int Part)>();
        foreach (var row in rows)
        {
            if (centred.Contains(row[0].Row))
                continue;
            for (var p = 1; p < row.Count; p++)
            {
                var (before, after) = (row[p - 1], row[p]);
                if (gutters.Any(g => g.Start >= before.Right - 2 && g.End <= after.Left + 2))
                    continue;
                candidates.Add((before.Row, p, after.Left));
                var number = before.Words.Count == 1 && ListStart.IsMatch(before.Words[0].Text);
                if (number || after.Left - before.Right > 6 * Math.Max(before.Size, after.Size))
                    tabs.Add((before.Row, p));
            }
        }
        if (tabs.Count == 0 && centred.Count == 0)
            return null;
        for (var grown = true; grown;)
        {
            grown = false;
            foreach (var (row, part, x) in candidates)
            {
                if (!tabs.Contains((row, part)) && candidates.Any(c => tabs.Contains((c.Row, c.Part)) && Math.Abs(c.Row - row) <= 2 && Math.Abs(c.X - x) <= 1.5))
                    grown |= tabs.Add((row, part));
            }
        }

        var result = new List<TextLine>();
        foreach (var row in rows)
        {
            if (centred.Contains(row[0].Row))
            {
                result.AddRange(JoinRows(row));
                continue;
            }
            var current = row[0];
            for (var p = 1; p < row.Count; p++)
            {
                if (tabs.Contains((current.Row, p)))
                {
                    var joined = new TextLine([.. current.Words, .. row[p].Words], current.Row);
                    joined.Tabs.AddRange(current.Tabs);
                    joined.Tabs.Add(current.Words.Count);
                    current = joined;
                }
                else
                {
                    result.Add(current);
                    current = row[p];
                }
            }
            result.Add(current);
        }
        return result;
    }

    // ───────────────────────── Paragraphs ─────────────────────────

    /// <summary>
    /// Stacks lines into paragraphs. A line continues the paragraph right above it when it is close below (at most
    /// about one line pitch), overlaps it horizontally and has a similar size, unless it starts a new paragraph: a
    /// bullet or number, a first-line indent, or a previous line that ended early (its next word would have fit).
    /// </summary>
    private static List<Item> Paragraphs(List<TextLine> lines)
    {
        var items = new List<Item>();
        var pagePitch = DominantPitch(lines);
        var textLeft = lines.Count > 0 ? lines.Min(l => l.Left) : 0;
        var (usualRight, usualCount) = lines.GroupBy(l => Math.Round(l.Right)).OrderByDescending(g => g.Count()).ThenByDescending(g => g.Key)
            .Select(g => (g.Key, g.Count())).FirstOrDefault();
        foreach (var line in lines)
        {
            Item? best = null;
            var bestDistance = double.MaxValue;
            foreach (var item in items)
            {
                if (line.Tabs.Count > 0)
                    break; // a tabbed row starts its own paragraph
                var last = item.Lines[^1];
                // Table-of-contents entries (title, dot leader, page number) are one paragraph each.
                if (line.LeaderIndex >= 0 || item.Lines[0].LeaderIndex >= 0)
                    continue;
                // A tabbed row continues only with text under its last part (the wrapped text of "1.  Text …").
                var head = item.Lines[0];
                if (head.Tabs.Count > 0 && Math.Abs(line.Left - head.Words[head.Tabs[^1]].Left) > 0.5 * line.Size)
                    continue;
                var distance = last.Baseline - line.Baseline;
                var size = Math.Max(last.Size, line.Size);
                // A fixed line spacing (23 pt for 12 pt text is 1.92 em) is no paragraph gap: the page's usual pitch stays inside.
                var spaced = pagePitch > 0 && Math.Abs(distance - pagePitch) <= 0.08 * pagePitch;
                // Sizes must match closely: a 14 pt heading under 12 pt text is a paragraph of its own. The size of a line is
                // the one most of its characters have, so a single larger word (12 pt in 10.5 pt text) does not split the paragraph.
                var mainSize = Math.Max(last.MainSize, line.MainSize);
                if (distance <= 0 || (distance > 1.9 * size && !spaced) || Math.Abs(last.MainSize - line.MainSize) > Math.Max(1.0, 0.08 * mainSize))
                    continue;
                if (item.Lines.Count >= 2 && distance > 1.3 * Pitch(item))
                    continue; // more space than between the lines so far: a new paragraph
                // A single line has no pitch of its own yet: the page's usual one, when it fits text this size, tells the
                // space after a paragraph ("Kính gửi: …" 22.5 pt above "Căn cứ …" in 16 pt body lines) from the next line.
                if (item.Lines.Count == 1 && pagePitch >= mainSize && pagePitch <= 1.5 * mainSize && distance > 1.3 * pagePitch)
                    continue;
                var overlap = Math.Min(item.Right, line.Right) - Math.Max(item.Left, line.Left);
                if (overlap < 0.3 * Math.Min(item.Width, line.Right - line.Left) && !WrapsShort(item, line, usualRight))
                    continue;
                if (item.Lines.Count == 1 && OtherHeadingLine(last, line))
                    continue;
                // A heading in capitals goes on in capitals; a line ending with a stop where the next word had room ends there.
                if (IsCapitalLine(last) && line.Words.Any(w => w.Text.Any(char.IsLower)))
                    continue;
                // "Thời gian: … (thứ Hai)." and "Địa điểm: …" at the same edge, each with a bold label: two paragraphs.
                if (last.Last.Text[^1] is '.' or ';' && last.Last.Format.Bold != true && line.First.Format.Bold == true && !AllBold(line)
                    && last.Words[0].Format.Bold == true && Math.Abs(last.Left - line.Left) <= 1.5)
                    continue;
                if (!line.RightToLeft && last.Last.Text[^1] is '.' or ';' && !last.Last.Recognized
                    && last.Right + 0.3 * line.Size + (line.First.Right - line.First.Left) < usualRight - 1 && usualCount >= 3)
                    continue;
                if (distance < bestDistance)
                    (best, bestDistance) = (item, distance);
            }

            if (best is not null && !StartsParagraph(best, line, textLeft))
            {
                best.Lines.Add(line);
            }
            else
            {
                var item = new Item();
                item.Lines.Add(line);
                items.Add(item);
            }
        }
        return items;
    }

    /// <summary>
    /// The last word or two of a paragraph of two lines, ending left of its indented first line ("1. Thời gian: … (thứ" /
    /// "Sáu)."): the first line is full, and the second starts at most a few em before it.
    /// </summary>
    private static bool WrapsShort(Item item, TextLine line, double usualRight)
    {
        var first = item.Lines[0];
        var em = line.Size;
        return item.Lines.Count == 1 && first.Left - line.Left is var indent && indent > 0.8 * em && indent <= 6 * em
               && line.Right <= first.Left + em && first.Right <= usualRight + 1
               && first.Right + 0.3 * em + (line.First.Right - line.First.Left) > usualRight - 0.5 * em
               && first.Right - first.Left > 10 * em;
    }

    private static bool AllBold(TextLine line) => line.Words.All(w => w.Format.Bold == true);

    /// <summary>
    /// Two lines on a common centre, one bold and the other not ("Độc lập - Tự do - Hạnh phúc" over the place and date):
    /// lines of a heading, not of a paragraph.
    /// </summary>
    private static bool OtherHeadingLine(TextLine above, TextLine line) =>
        (AllBold(above) && line.Words.All(w => w.Format.Bold != true) || AllBold(line) && above.Words.All(w => w.Format.Bold != true))
        && Math.Abs(above.Left + above.Right - line.Left - line.Right) / 2 <= Math.Max(3, 0.5 * line.Size)
        && Math.Abs(above.Right - above.Left - (line.Right - line.Left)) > line.Size;

    /// <summary>
    /// The line pitch (baseline to baseline, in points) most lines of the page have to the line right below them
    /// (same size, overlapping horizontally, between 1 and 2.6 em); 0 when fewer than three pairs agree.
    /// </summary>
    private static double DominantPitch(List<TextLine> lines)
    {
        var pitches = new List<double>();
        foreach (var line in lines)
        {
            var nearest = double.MaxValue;
            foreach (var other in lines)
            {
                var distance = line.Baseline - other.Baseline;
                if (distance < 0.8 * line.Size || distance >= nearest || Math.Abs(line.Size - other.Size) > 0.5)
                    continue;
                var overlap = Math.Min(line.Right, other.Right) - Math.Max(line.Left, other.Left);
                if (overlap < 0.3 * Math.Min(line.Right - line.Left, other.Right - other.Left))
                    continue;
                nearest = distance;
            }
            if (nearest >= line.Size && nearest <= 2.6 * line.Size)
                pitches.Add(Math.Round(nearest * 2) / 2);
        }

        var bestPitch = 0.0;
        var bestCount = 0;
        foreach (var candidate in pitches.Distinct())
        {
            var count = pitches.Count(p => Math.Abs(p - candidate) <= 0.5);
            if (count > bestCount || (count == bestCount && candidate < bestPitch))
                (bestPitch, bestCount) = (candidate, count);
        }
        return bestCount >= 3 ? bestPitch : 0;
    }

    /// <summary>
    /// Recognized print that goes on in the middle of a sentence: the line starts with a small letter and the one before
    /// it ended without a stop. Where a line of a scan ends is only roughly known, and the narrow columns of a table leave
    /// room for one more short word on many lines.
    /// </summary>
    private static bool RunsOn(TextLine previous, TextLine line) =>
        line.First.Recognized && previous.Last.Recognized && char.IsLower(line.First.Text[0]) && !ListStart.IsMatch(line.First.Text)
        && previous.Last.Text[^1] is not ('.' or ';' or ':' or '!' or '?');

    /// <param name="textLeft">Where the leftmost line of the text (the page or the cell) starts.</param>
    private static bool StartsParagraph(Item item, TextLine line, double textLeft)
    {
        var last = item.Lines[^1];
        var em = line.Size;
        if (ListStart.IsMatch(line.First.Text))
            return true;
        var listItem = ListStart.IsMatch(item.Lines[0].First.Text) || item.Lines[0].Tabs.Count > 0;
        var firstWord = line.First.Right - line.First.Left;
        if (line.RightToLeft && last.RightToLeft)
        {
            // The same, mirrored: right-to-left lines start at the right.
            var bodyRight = item.Lines.Count > 1 ? item.Lines.Skip(1).Max(l => l.Right) : last.Right;
            if (line.Right < bodyRight - 0.8 * em && !listItem && (item.Lines.Count > 1 || line.Right < last.Right - 0.8 * em))
                return true;
            var start = Math.Min(item.Left, line.Left);
            return last.Left - 0.3 * em - firstWord > start + 0.5 * em && item.Right - start > 10 * em;
        }

        // First-line indent: this line starts further right than the paragraph's other lines. A list item's lines may
        // hang under its text ("1.  Text", wrapped under "Text"); the "- " items of Vietnamese documents wrap to the margin
        // instead, and a line under such an item that starts where its dash does is the next paragraph.
        var bodyLeft = item.Lines.Count > 1 ? item.Lines.Skip(1).Min(l => l.Left) : last.Left;
        var head = item.Lines[0];
        var hanging = listItem && (item.Lines.Count == 1 || bodyLeft > head.Left - 0.3 * em);
        if (line.Left > bodyLeft + 0.8 * em && !hanging && (item.Lines.Count > 1 || line.Left > last.Left + 0.8 * em))
            return true;
        if (listItem && head.Tabs.Count == 0 && Math.Abs(line.Left - head.Left) <= 0.3 * em && head.Left > textLeft + 0.8 * em
            && (item.Lines.Count == 1 || bodyLeft < head.Left - 0.3 * em))
            return true;

        if (RunsOn(last, line))
            return false;

        // The previous line ended although the next word would have fitted: the paragraph ended there.
        var right = Math.Max(item.Right, line.Right);
        return last.Right + 0.3 * em + firstWord < right - 0.5 * em && right - item.Left > 10 * em;
    }

    // ───────────────────────── Reading order ─────────────────────────

    /// <summary>
    /// Finds the right edge justified paragraphs of the page share: where at least three lines that are not the last of a
    /// paragraph end together (within half a point) and are at least 40 % of such lines. A wider item elsewhere on the
    /// page (a date line, a signature block) moves the container's edge past it, so lines ending at the shared edge
    /// are still told apart from ragged ones.
    /// </summary>
    private static List<Item> MarkJustifyEdge(List<Item> items)
    {
        var rights = items.Where(i => !i.IsPicture && !i.IsTable && !i.RightToLeft && i.Lines.Count >= 2)
            .SelectMany(i => i.Lines.Take(i.Lines.Count - 1).Select(l => l.Right)).ToList();
        if (rights.Count < 3)
            return items;
        var best = rights.Select(r => (Edge: r, Count: rights.Count(o => Math.Abs(o - r) <= 0.5))).MaxBy(x => x.Count);
        if (best.Count < 3 || best.Count < rights.Count * 0.4)
            return items;
        foreach (var item in items)
            item.JustifyRight = best.Edge;
        return items;
    }

    /// <summary>
    /// Marks single lines that start where the first lines of at least two of the page's indented paragraphs do: a line that
    /// happens to end as far from the right ("2. Thời gian: … (Thứ Hai).") is no centred one.
    /// </summary>
    private static List<Item> MarkIndents(List<Item> items)
    {
        var starts = items.Where(i => !i.IsPicture && !i.IsTable && !i.RightToLeft && i.Lines.Count >= 2 && i.Lines[0].Left > i.Lines[1].Left + i.Size)
            .Select(i => i.Lines[0].Left).ToList();
        foreach (var item in items.Where(i => i.Lines.Count == 1 && !i.RightToLeft))
            item.SharesIndent = starts.Count(s => Math.Abs(s - item.Left) <= 1.5) >= 2;
        return items;
    }

    /// <summary>Orders a page's paragraphs and pictures for reading and sets the column each one sits in.</summary>
    private static List<Item> ReadingOrder(List<Item> items)
    {
        if (items.Count == 0)
            return items;
        var areaLeft = items.Min(i => i.Left);
        var areaRight = items.Max(i => i.Right);
        foreach (var item in items)
            (item.ContainerLeft, item.ContainerRight) = (areaLeft, areaRight);

        var gutters = Gutters(items, areaLeft, areaRight);
        if (gutters.Count == 0)
            return [.. items.OrderByDescending(i => i.Top).ThenBy(i => i.Left)];

        // Column bounds between the gutters.
        var edges = new List<double> { areaLeft };
        foreach (var (start, end) in gutters)
            edges.AddRange([start, end]);
        edges.Add(areaRight);
        int ColumnOf(Item item)
        {
            var center = (item.Left + item.Right) / 2;
            for (var c = 0; c < edges.Count / 2; c++)
            {
                if (center <= edges[2 * c + 1] + 1)
                    return c;
            }
            return edges.Count / 2 - 1;
        }
        bool Spans(Item item) => gutters.Any(g => item.Left < g.Start - 1 && item.Right > g.End + 1);

        var columnItems = items.Where(i => !Spans(i)).ToList();
        foreach (var item in columnItems)
        {
            var column = ColumnOf(item);
            var members = columnItems.Where(i => ColumnOf(i) == column).ToList();
            (item.ContainerLeft, item.ContainerRight) = (members.Min(i => i.Left), members.Max(i => i.Right));
        }

        // Spanning items split the page into bands; each band is read column by column.
        var result = new List<Item>();
        var remaining = columnItems.ToList();
        foreach (var separator in items.Where(Spans).OrderByDescending(i => i.Top))
        {
            var above = remaining.Where(i => i.Top > separator.Top).ToList();
            result.AddRange(above.OrderBy(ColumnOf).ThenByDescending(i => i.Top));
            remaining.RemoveAll(above.Contains);
            result.Add(separator);
        }
        result.AddRange(remaining.OrderBy(ColumnOf).ThenByDescending(i => i.Top));
        return result;
    }

    /// <summary>
    /// Vertical strips between columns: no narrow item crosses them, text lies on both sides next to each other over
    /// several lines, and the strip is at least a few points wide.
    /// </summary>
    private static List<(double Start, double End)> Gutters(List<Item> items, double left, double right)
    {
        var width = right - left;
        var narrow = items.Where(i => i.Width < width * 0.6).ToList();
        // Broken matrices put text at 1e300: no page is 70 m wide, and a strip for every 2 pt would take all memory.
        if (narrow.Count < 2 || width is not (>= 100 and <= 200_000))
            return [];

        const double Bin = 2;
        var bins = (int)Math.Ceiling(width / Bin);
        var covered = new bool[bins];
        foreach (var item in narrow)
        {
            for (var b = Math.Max(0, (int)((item.Left - left) / Bin)); b < Math.Min(bins, (int)Math.Ceiling((item.Right - left) / Bin)); b++)
                covered[b] = true;
        }

        var gutters = new List<(double, double)>();
        for (var b = 0; b < bins;)
        {
            if (covered[b])
            {
                b++;
                continue;
            }
            var start = b;
            while (b < bins && !covered[b])
                b++;
            var (gapLeft, gapRight) = (left + start * Bin, left + b * Bin);
            if (start == 0 || b >= bins || gapRight - gapLeft < 6)
                continue;

            // Real columns: both sides hold a good share of the page's text height (a heading and a date on one line
            // do not), with text next to each other over a few lines.
            var leftSide = narrow.Where(i => i.Right <= gapLeft + 1).ToList();
            var rightSide = narrow.Where(i => i.Left >= gapRight - 1).ToList();
            var textHeight = Math.Max(1, (items.Max(i => i.Top) - items.Min(i => i.Bottom)) * 0.2);
            static double Height(List<Item> side) => side.Sum(i => i.Top - i.Bottom);
            static int Lines(List<Item> side) => side.Sum(i => Math.Max(1, i.Lines.Count));
            var overlapping = leftSide.Any(l => rightSide.Any(r => Math.Min(l.Top, r.Top) - Math.Max(l.Bottom, r.Bottom) > 2 * Math.Max(l.Size, r.Size)));
            if (Height(leftSide) >= textHeight && Height(rightSide) >= textHeight && Lines(leftSide) >= 3 && Lines(rightSide) >= 3 && overlapping)
                gutters.Add((gapLeft, gapRight));
        }
        return gutters;
    }
}
