// Raised marks, footnotes and page numbers of PDF → DOCX, for PdfDocumentReader (TG7).
//
// A footnote's mark ("tại phòng họp số 2¹") is drawn small and above the line. Read as a word of its own it became a
// line, then a paragraph, between the lines it stood on, and the note at the foot of the page a paragraph after the
// signature, which ran onto a page of its own. The mark joins its line as superscript, and a note under the text whose
// number is marked in it becomes a real footnote: Word keeps it at the foot of the page.
//
// Page numbers are left out of the text (they are no part of it), but a document has them: numbers that count the pages
// at one place become an automatic number in the header or the footer.

using TsuFiles.Engines.Hwp.Hwpx;

namespace TsuFiles.Engines.Pdf;

internal sealed partial class PdfDocumentReader
{
    /// <summary>Link target standing for a footnote until the document is built (no address starts with it).</summary>
    private const string NoteTarget = "\u0001note:";

    /// <summary>A footnote: its number and the lines of its text (without the number).</summary>
    private sealed record Footnote(int Number, List<TextWord> Words);

    /// <summary>
    /// Whether <paramref name="mark"/> stands raised beside <paramref name="text"/>: clearly smaller, its baseline above the
    /// other's but inside its letters.
    /// </summary>
    private static bool RaisedBeside(TextWord mark, TextWord text)
    {
        var rise = mark.Baseline - text.Baseline;
        var gap = Math.Max(text.Left - mark.Right, mark.Left - text.Right);
        return mark.Size <= 0.8 * text.Size && rise >= 0.15 * text.Size && rise <= 0.6 * text.Size && gap >= -0.3 * text.Size && gap <= 0.35 * text.Size;
    }

    /// <summary>
    /// Raised marks (up to four characters) as superscript words of the line they stand on, in its size (Word draws
    /// superscript smaller by itself), and joined to the word they follow.
    /// </summary>
    private static void JoinRaisedMarks(List<TextWord> words)
    {
        // Only words a little lower than the mark can be beside it. A page made of tens of thousands of marks is no text.
        var order = Enumerable.Range(0, words.Count).OrderBy(i => words[i].Baseline).ToArray();
        var baselines = order.Select(i => words[i].Baseline).ToArray();
        var largest = words.Select(w => w.Size).DefaultIfEmpty().Max();
        var left = 20_000_000;
        for (var i = 0; i < words.Count; i++)
        {
            var mark = words[i];
            if (mark.Text.Length > 4 || mark.Recognized || mark.Size > 0.8 * largest)
                continue;
            var beside = new List<TextWord>();
            var from = FirstAtLeast(baselines, mark.Baseline - 0.6 * largest);
            for (var k = from; k < order.Length && baselines[k] <= mark.Baseline + 0.01; k++)
            {
                if (--left < 0)
                    return;
                if (order[k] != i && words[order[k]] is var w && RaisedBeside(mark, w))
                    beside.Add(w);
            }
            if (beside.Count == 0)
                continue;
            var before = beside.Where(w => w.Right <= mark.Left + 0.3 * w.Size).MaxBy(w => w.Right);
            var text = before ?? beside.MinBy(w => w.Left)!;
            words[i] = mark with
            {
                Baseline = text.Baseline,
                Size = text.Size,
                Format = mark.Format with { Size = text.Format.Size, Superscript = true },
                Glued = before is not null,
            };
        }

        static int FirstAtLeast(double[] sorted, double value)
        {
            var (low, high) = (0, sorted.Length);
            while (low < high)
            {
                var middle = (low + high) / 2;
                if (sorted[middle] < value)
                    low = middle + 1;
                else
                    high = middle;
            }
            return low;
        }
    }

    /// <summary>
    /// Takes the footnotes at the foot of a page out of <paramref name="words"/>: text smaller than the page's, under all of
    /// it, each starting with a raised number that also stands raised in the text above. The mark in the text becomes the
    /// place of the note (<see cref="NoteTarget"/>).
    /// </summary>
    private static List<Footnote> TakeFootnotes(List<TextWord> words)
    {
        var marks = words.Where(w => w.Format.Superscript == true && int.TryParse(w.Text, out var n) && n is > 0 and < 1000).ToList();
        if (marks.Count < 2)
            return [];
        var body = words.GroupBy(w => Math.Round(w.Size * 2) / 2).OrderByDescending(g => g.Sum(w => w.Text.Length)).First().Key;
        // A note's number starts its line, before smaller text than the page's.
        var starts = marks.Where(m => !m.Glued && m.Size <= body - 1 && !words.Any(w => w != m && w.Right <= m.Left + 1 && Math.Abs(w.Baseline - m.Baseline) <= 0.5 * m.Size))
            .OrderByDescending(m => m.Baseline).ToList();
        if (starts.Count == 0)
            return [];
        var foot = NotesOnly(words.Where(w => w.Baseline <= starts[0].Baseline + 0.3 * starts[0].Size), starts[^1]);
        if (foot.Any(w => w.Size > body - 1) || foot.Count == words.Count)
            return [];

        var notes = new List<Footnote>();
        var places = new List<TextWord>();
        for (var i = 0; i < starts.Count; i++)
        {
            var (top, end) = (starts[i].Baseline + 0.3 * starts[i].Size, i + 1 < starts.Count ? starts[i + 1].Baseline + 0.3 * starts[i + 1].Size : double.MinValue);
            var number = int.Parse(starts[i].Text, System.Globalization.CultureInfo.InvariantCulture);
            var references = marks.Where(m => m.Glued && !foot.Contains(m) && m.Text == starts[i].Text).ToList();
            var text = foot.Where(w => w != starts[i] && w.Baseline <= top && w.Baseline > end).ToList();
            if (references.Count != 1 || text.Count == 0)
                return [];
            notes.Add(new Footnote(number, text));
            places.Add(references[0]);
        }
        foreach (var place in places)
            words[words.IndexOf(place)] = place with { Link = NoteTarget + place.Text };
        words.RemoveAll(foot.Contains);
        return notes;
    }

    /// <summary>
    /// The words at the foot of a page without what stands under the last note: the page's number, or a line of its own
    /// further down.
    /// </summary>
    private static List<TextWord> NotesOnly(IEnumerable<TextWord> foot, TextWord last)
    {
        var kept = new List<TextWord>();
        var baseline = last.Baseline;
        foreach (var line in foot.OrderByDescending(w => w.Baseline)
                     .GroupBy(w => w.Baseline >= last.Baseline - 0.5 * last.Size ? double.MaxValue : Math.Round(w.Baseline)))
        {
            if (line.Key != double.MaxValue)
            {
                var (first, size) = (line.First(), line.Max(w => w.Size));
                var number = line.Count() == 1 && first.Text.All(char.IsAsciiDigit) && first.Left > last.Left + 3 * size;
                if (number || baseline - first.Baseline > 2 * size)
                    break;
                baseline = first.Baseline;
            }
            kept.AddRange(line);
        }
        return kept;
    }

    /// <summary>Word numbers the notes of a document one after the other: only then are they its footnotes.</summary>
    private static bool NumberedThrough(List<PageContent> pages) =>
        pages.SelectMany(p => p.Notes).Select(n => n.Number).SequenceEqual(Enumerable.Range(1, pages.Sum(p => p.Notes.Count)));

    /// <summary>
    /// Puts the notes at their marks in <paramref name="document"/>; without <paramref name="notes"/> (they stay paragraphs)
    /// the marks become plain superscript again. A note whose mark is gone (it stood in a header left out) stays as a
    /// paragraph at the end.
    /// </summary>
    private static void PlaceNotes(HDocument document, Dictionary<int, Footnote>? notes)
    {
        var placed = new HashSet<int>();
        foreach (var section in document.Sections)
            Visit(section.Blocks);
        if (notes is not null && document.Sections.Count > 0)
            document.Sections[^1].Blocks.AddRange(notes.Values.Where(n => !placed.Contains(n.Number)).SelectMany(n => Note(n).Blocks));

        void Visit(List<HBlock> blocks)
        {
            foreach (var block in blocks)
            {
                if (block is HTable table)
                {
                    foreach (var cell in table.Rows.SelectMany(r => r.Cells))
                        Visit(cell.Blocks);
                }
                if (block is not HParagraph paragraph)
                    continue;
                for (var i = 0; i < paragraph.Inlines.Count; i++)
                {
                    if (paragraph.Inlines[i] is not HLink { Target: var target } link || !target.StartsWith(NoteTarget, StringComparison.Ordinal))
                        continue;
                    // A link in the PDF may be written to look like one: it has no note, and stays the text it is.
                    var note = int.TryParse(target.AsSpan(NoteTarget.Length), System.Globalization.CultureInfo.InvariantCulture, out var number)
                        ? notes?.GetValueOrDefault(number) : null;
                    if (note is not null)
                        placed.Add(note.Number);
                    paragraph.Inlines[i] = note is null ? link.Content[0] : Note(note);
                }
            }
        }

        static HNote Note(Footnote footnote)
        {
            var note = new HNote(endnote: false);
            foreach (var item in Paragraphs(Lines(footnote.Words)))
            {
                var paragraph = new HParagraph { Format = new HParaFormat(Align: item.Lines.Count > 1 ? HAlign.Justify : HAlign.Left, Before: 0, After: 0) };
                Runs(item, paragraph.Inlines, item.RightToLeft);
                note.Blocks.Add(paragraph);
            }
            return note;
        }
    }

    // ───────────────────────── Page numbers ─────────────────────────

    /// <summary>The automatic page number of a document: <paramref name="Baseline"/> from the paper's top edge, or its bottom edge.</summary>
    private sealed record PageNumbers(bool AtTop, double Baseline, double Size, HCharFormat Format, HAlign Align, bool OnFirst);

    /// <summary>
    /// Bare numbers that count the pages ("2" on the second page) at one place at the top or the bottom of every page but
    /// the first, which administrative documents leave without; null when a page has none or another. The pages count as
    /// they come out in the document, without the blank ones left out: Word's own number counts those pages.
    /// </summary>
    private static PageNumbers? FindPageNumbers(List<PageContent> pages)
    {
        if (pages.Count < 2 || pages.Any(p => p.Scanned))
            return null;
        var found = new List<(PageContent Page, Item Item, bool Top)>();
        foreach (var (position, page) in pages.Index())
        {
            var number = (position + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
            var item = page.Items.FirstOrDefault(i => !i.IsPicture && !i.IsTable && i.Lines.Count == 1 && i.Text == number
                                                      && (i.Top > page.Height * 0.9 || i.Bottom < page.Height * 0.1));
            if (item is not null)
                found.Add((page, item, item.Top > page.Height / 2));
            else if (position > 0)
                return null;
        }
        if (found.Count == 0 || found.Any(f => f.Top != found[0].Top))
            return null;
        var baselines = found.Select(f => f.Top ? f.Page.Height - f.Item.Lines[0].Baseline : f.Item.Lines[0].Baseline).ToList();
        if (baselines.Max() - baselines.Min() > 15)
            return null;
        var (sample, word) = (found[0], found[0].Item.Lines[0].Words[0]);
        var center = (sample.Item.Left + sample.Item.Right) / 2 / sample.Page.Width;
        return new PageNumbers(sample.Top, Median(baselines), word.Size, word.Format,
            center < 0.4 ? HAlign.Left : center > 0.6 ? HAlign.Right : HAlign.Center, found[0].Page == pages[0]);
    }

    /// <summary>Distance (points) from the paper's edge to the line of the page number, and the height of that line.</summary>
    private static (double Edge, double Height) NumberLine(PageNumbers numbers)
    {
        var height = 1.15 * numbers.Size;
        var edge = numbers.AtTop ? numbers.Baseline - (height - Descent * numbers.Size) : numbers.Baseline - Descent * numbers.Size;
        return (Math.Max(MinMargin / 2, edge), height);
    }

    /// <summary>Whether the text of a page without the number goes down to the line where the other pages have it.</summary>
    private static bool ReachesNumberLine(PageContent page, PageNumbers numbers, double lineRatio)
    {
        if (numbers.OnFirst || numbers.AtTop || page.Items.Count == 0)
            return false;
        var (edge, height) = NumberLine(numbers);
        return page.Items.Min(i => BoxBottom(i, lineRatio)) < edge + height + 6;
    }

    /// <summary>The page with room for its number between the paper's edge and the text, which stays where it is.</summary>
    private static HPage WithNumberLine(HPage page, PageNumbers numbers)
    {
        var (edge, height) = NumberLine(numbers);
        if (numbers.AtTop)
        {
            var header = Hwp(Math.Min(edge, Math.Max(MinMargin / 2, page.Top / Unit - height)));
            return header >= page.Top ? page : page with { Top = header, Header = page.Top - header };
        }
        var bottom = Math.Max(page.Bottom, Hwp(edge + height));
        return page with { Bottom = Hwp(edge), Footer = bottom - Hwp(edge) };
    }

    private static void AddPageNumbers(HSection section, PageNumbers numbers, bool firstSection)
    {
        var paragraph = new HParagraph { Format = new HParaFormat(Align: numbers.Align, Before: 0, After: 0) };
        paragraph.Inlines.Add(new HField(HFieldKind.PageNumber, numbers.Format));
        var line = new HHeaderFooter(HPageType.Both);
        line.Blocks.Add(paragraph);
        (numbers.AtTop ? section.Headers : section.Footers).Add(line);
        if (!firstSection || numbers.OnFirst)
            return;
        if (numbers.AtTop)
            section.HideFirstHeader = true;
        else
            section.HideFirstFooter = true;
    }
}
