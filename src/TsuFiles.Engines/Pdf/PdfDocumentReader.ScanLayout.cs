// Scanned pages whose text was recognized (PdfOptions.Ocr), in the flowing layout of PDF → DOCX: the page becomes
// editable Word content, not the scan with text boxes on it.
//
// A scan has no vector drawing: its tables are pixels. The rendered page gives them back:
//
//  * Rules (ScanRules): long thin runs of dark, neutral pixels, horizontal and vertical, joined across the rows a
//    slightly turned scan spreads them over. They go to the same grid finder as a born-digital PDF's lines
//    (PdfDocumentReader.Tables), so the scan's tables become real Word tables with the words in their cells.
//  * The words' size, weight and colour (RecognizedWords): measured from their strokes, in Times New Roman, the font
//    of Vietnamese administrative documents. Black print stays the automatic colour, so it reads in Word's dark mode.
//  * Marks (ScanMarks): with the words painted out, what is left in colour (a red seal, a blue signature) is cut out
//    as a picture with a transparent paper, and goes where it lies (the signature block's cell).
//
// Before 26.12 the recognized words were written in text boxes on the cleaned scan (the exact layout): Word's dark
// mode showed the automatic-colour text white on the white picture, and the text could not be edited as a document.

using SkiaSharp;
using TsuFiles.Engines.Hwp.Hwpx;
using UglyToad.PdfPig.Core;

namespace TsuFiles.Engines.Pdf;

internal sealed partial class PdfDocumentReader
{
    /// <summary>
    /// Reads the scan behind the recognized words of a page: sizes and weighs the words in <paramref name="words"/>
    /// and returns the rules of its tables, the pictures of its seals, signatures and stamps (which may lie across text) and
    /// those of its diagrams.
    /// </summary>
    private (List<Rule> Rules, List<Item> Marks, List<Item> Diagrams) ReadScan(PageContent content, List<TextWord> words)
    {
        using var bitmap = Render(content.Index, annotations: false);
        var rules = ScanRules.Find(bitmap, content.Width, content.Height);
        RemoveRuleBars(words);
        // What was read inside a black seal is its own lettering in a circle: it stays in the seal's picture.
        foreach (var (x, y, radius) in ScanRules.BlackSeals(bitmap, bitmap.Width * 72 / content.Width))
        {
            var (centerX, centerY) = (x * content.Width / bitmap.Width, content.Height - y * content.Height / bitmap.Height);
            var reach = radius * content.Width / bitmap.Width;
            content.Seals.Add(new PdfRectangle(centerX - reach, centerY - reach, centerX + reach, centerY + reach));
            words.RemoveAll(w => w.Recognized && Math.Pow((w.Left + w.Right) / 2 - centerX, 2) + Math.Pow((w.Bottom + w.Top) / 2 - centerY, 2) < reach * reach);
        }
        var paperRules = rules.ToList();
        var (diagrams, stamps) = TakeFigures(rules, words, content);
        using var original = bitmap.Copy();
        var strokes = RecognizedWords.Clean(bitmap, words, content.Width, content.Height);
        RecognizedWords.Size(words, strokes, bold => _fonts.Get(FallbackFont, bold, false));
        var drop = new HashSet<int>();
        for (var i = 0; i < words.Count; i++)
        {
            if (!words[i].Recognized)
                continue;
            // A letter or two over no ink is a speck Tesseract read ("ĩ" beside "Chương I"): it would split its line.
            if (!strokes.ContainsKey(i) && words[i].Text.Length <= 2)
                drop.Add(i);
            // So would the accents of a line read as a line of their own ("Ẩ M4" of 5 pt over 14 pt print).
            if (IsPartOfPrint(words, i))
                drop.Add(i);
            words[i] = words[i] with { Format = words[i].Format with { Font = FallbackFont, Color = words[i].Format.Color is "#000000" ? null : words[i].Format.Color } };
        }

        // Seals and signatures: what is left in colour. A word printed in the mark's colour inside it is part of it (the
        // "CÔNG VĂN ĐẾN" stamp with its handwritten number) and goes with the picture; black words across it stay text.
        var marks = new List<Item>();
        var figures = diagrams.Concat(stamps).ToList();
        var black = Bounded(ScanRules.BlackMarks(bitmap, content.Width, content.Height, paperRules)
            .Where(b => figures.All(f => Intersection(f, b) <= 0)).ToList(), content);
        // Read once: Pixels copies the whole page each time.
        var source = new Lazy<SKColor[]>(() => original.Pixels);
        var cleaned = new Lazy<SKColor[]>(() => bitmap.Pixels);
        foreach (var colour in Bounded(ScanRules.Marks(bitmap, content.Width, content.Height), content))
        {
            if (figures.Any(f => Intersection(f, colour) >= 0.5 * Area(colour)))
                continue;
            // A black signature that runs through the seal goes with it, whole.
            var bounds = colour;
            foreach (var part in black.Where(b => Intersection(b, colour) > 0).ToList())
            {
                bounds = Union(bounds, part);
                black.Remove(part);
            }
            if (CropMark(original, source.Value, cleaned.Value, bounds, content) is not { } path)
                continue;
            marks.Add(new Item { PicturePath = path, PictureBounds = bounds, IsMark = true });
            for (var i = 0; i < words.Count; i++)
            {
                var word = words[i];
                if (word.Recognized && word.Format.Color is not null && word.Left >= bounds.Left && word.Right <= bounds.Right
                    && word.Bottom >= bounds.Bottom && word.Top <= bounds.Top)
                    drop.Add(i);
            }
        }
        foreach (var i in drop.OrderDescending())
            words.RemoveAt(i);
        // Black ink on see-through paper would be lost on a dark page: these keep white paper where no text lies in them.
        foreach (var bounds in black)
        {
            var free = words.All(w => Intersection(bounds, new PdfRectangle(w.Left, w.Bottom, w.Right, w.Top)) <= 0);
            if (CropMark(original, source.Value, cleaned.Value, bounds, content, paper: free) is { } path)
                marks.Add(new Item { PicturePath = path, PictureBounds = bounds, IsMark = true });
        }
        List<Item> Whole(List<PdfRectangle> boxes) => boxes.Select(b => Grown(b, 2))
            .Select(b => new Item { PicturePath = CropMark(original, source.Value, source.Value, b, content, paper: true), PictureBounds = b })
            .Where(i => i.PicturePath is not null).ToList();
        marks.AddRange(Whole(stamps));
        return (rules, marks, Whole(diagrams));
    }

    /// <summary>Most marks cut out of a page one by one, and most they may cover together (in pages).</summary>
    private const int MaxMarks = 100;
    private const double MaxMarkPages = 1.5;

    /// <summary>
    /// The marks as they are or, when there are too many or they lie over each other again and again (a page of slanted
    /// strokes), one that takes them all: nothing is lost, and the page costs one picture rather than one per stroke.
    /// </summary>
    private static List<PdfRectangle> Bounded(List<PdfRectangle> marks, PageContent content) =>
        marks.Count > MaxMarks || marks.Sum(Area) > MaxMarkPages * content.Width * content.Height ? [marks.Aggregate(Union)] : marks;

    /// <summary>A tiny recognized word inside the box of a much larger one: accents or feet of its letters, read once more.</summary>
    private static bool IsPartOfPrint(List<TextWord> words, int index)
    {
        var word = words[index];
        var box = new PdfRectangle(word.Left, word.Bottom, word.Right, word.Top);
        // The size of a word of up to three characters is a guess from its width (".Ẳ" over "khoản"): where it stands
        // within the width of one word at least as long, the heights of the boxes tell better. A number filled in over a
        // row of dots is no accent: that row has no letters.
        bool Smaller(TextWord o) => word.Size <= 0.55 * o.Size
            || word.Text.Length <= 3 && word.Text.Length <= o.Text.Length && o.Text.Any(char.IsLetter) && word.Left >= o.Left - 1 && word.Right <= o.Right + 1
               && box.Height <= 0.62 * (o.Top - o.Bottom);
        return words.Any(o => o.Recognized && o.Text.Length > 1 && Smaller(o)
                              && Intersection(box, new PdfRectangle(o.Left, o.Baseline - 0.3 * o.Size, o.Right, o.Baseline + 1.05 * o.Size)) >= 0.4 * Area(box));
    }

    /// <summary>
    /// Lets the seals and signatures that lie across text float in front of it, at their place on the paper. In a paragraph
    /// of its own such a mark pushed the text under it down by its height, and full pages ran over onto a page more. A mark
    /// with no text beside it keeps its room.
    /// </summary>
    private static void FloatMarks(PageContent page, List<RuledTable> tables, List<Item> marks)
    {
        foreach (var mark in marks)
        {
            var box = mark.PictureBounds!.Value;
            bool Meets(double bottom, double top) => Math.Min(top, box.Top) - Math.Max(bottom, box.Bottom) > 3;
            // The foot of an emblem over a body's name reaches the line in the next column: that line is not beside it.
            bool Beside(TextWord w) => Meets(w.Bottom, w.Top)
                && (w.Right > box.Left && w.Left < box.Right || w.Bottom >= box.Bottom && w.Top <= box.Top
                    || Math.Min(w.Top, box.Top) - Math.Max(w.Bottom, box.Bottom) > 0.2 * box.Height);
            if (tables.SelectMany(t => t.Cells).FirstOrDefault(c => c.Pictures.Contains(mark)) is { } cell)
            {
                if (!cell.Words.Any(Beside))
                    continue;
                cell.Pictures.Remove(mark);
            }
            else if (page.Items.Any(i => i.Table is { } table
                ? table.Layout ? table.Cells.Any(c => c.Words.Any(Beside)) : Meets(i.Bottom, i.Top)
                : i.Lines.Any(l => l.Words.Any(Beside))))
            {
                page.Items.Remove(mark);
            }
            else
            {
                continue;
            }
            page.Overlays.Add(new Overlay(mark.PicturePath!, box, WithText: true));
        }
    }

    /// <summary>
    /// Sets the lines of the title beside a black seal each as a paragraph of its own. The first words of some are in the seal's
    /// picture, so the lines no longer share a middle: they ran together into one paragraph, under the seal and away from the
    /// words they go on from.
    /// </summary>
    private static List<Item> PartAtSeals(List<Item> items, List<PdfRectangle> seals)
    {
        if (seals.Count == 0)
            return items;
        bool Cut(TextLine line) => seals.Any(s => line.Left > (s.Left + s.Right) / 2
                                                  && Math.Min(line.Top, s.Top) - Math.Max(line.Bottom, s.Bottom) > 0.3 * line.Size);
        var result = new List<Item>();
        foreach (var item in items)
        {
            if (item.Lines.Count < 2 || !item.Lines.Any(Cut))
            {
                result.Add(item);
                continue;
            }
            Item? open = null;
            foreach (var line in item.Lines)
            {
                var cut = Cut(line);
                if (open is null || cut)
                    result.Add(open = new Item());
                open.Lines.Add(line);
                if (cut)
                    open = null;
            }
        }
        return result;
    }

    /// <summary>Takes the seals' ink off a page's picture before Tesseract reads it (<see cref="ScanRules.RemoveSeals"/>, <see cref="ScanRules.RemoveBlackSeals"/>).</summary>
    internal static bool RemoveSeals(SKBitmap bitmap, double dpi) => ScanRules.RemoveSeals(bitmap, dpi) | ScanRules.RemoveBlackSeals(bitmap, dpi);

    /// <summary>
    /// Finds where the running text of a recognized scan starts and ends and measures the page from there. What a scan has beside
    /// its text - the "CÔNG VĂN ĐẾN" stamp near the paper's edge, the two-column head that reaches out on both sides, a
    /// speck read as a letter - moved the left margin of the whole document (59-cp: 33 pt for the original's 103), so
    /// every line was longer than on the paper. Such an item now hangs out of the text area (<see cref="Item.HangsOut"/>).
    /// The same holds on the right, where the edge also decides what is centred: a speck near the paper's edge moved the
    /// middle of the page, and a centred title became an indented one.
    /// </summary>
    private static void MarkScanBody(PageContent page)
    {
        if (page.Items.Count > 0)
            page.ScanTop = page.Height - page.Items.Max(i => i.Top);
        // The wrapped lines of wide paragraphs: a first line may be indented, a stamp or a cell is narrow.
        var wide = page.Items.Where(i => !i.IsPicture && !i.IsTable && !i.RightToLeft && i.Lines.Count >= 2 && i.Width >= 0.4 * page.Width
                                         && i.Lines[0].Words.Any(w => w.Recognized)).ToList();
        var starts = wide.SelectMany(i => i.Lines.Skip(1).Select(l => l.Left)).Order().ToList();
        if (starts.Count < 3)
            return;
        // The leftmost edge that a quarter of them share: the lines of a tilted scan start a few points apart.
        const double Together = 6;
        var body = starts.First(s => starts.Count(o => o >= s && o <= s + Together) * 4 >= starts.Count
                                     || s >= starts[starts.Count / 2]);
        // On the right the full lines: all but a paragraph's last.
        var ends = wide.SelectMany(i => i.Lines.SkipLast(1).Select(l => l.Right)).OrderDescending().ToList();
        var bodyRight = ends.First(e => ends.Count(o => o <= e && o >= e - Together) * 4 >= ends.Count
                                        || e <= ends[ends.Count / 2]);
        page.BodyRight = bodyRight;
        foreach (var item in page.Items.Where(i => i.ContainerRight > bodyRight && i.ContainerLeft < bodyRight))
            item.ContainerRight = bodyRight;
        var area = page.Items.Min(i => i.Left);
        page.BodyLeft = body;
        if (body - area <= 2)
            return;
        foreach (var item in page.Items.Where(i => i.ContainerLeft < body && i.ContainerRight > body))
        {
            item.ContainerLeft = body;
            item.HangsOut = item.Left < body - 2;
        }
    }

    /// <summary>
    /// Tesseract reads a table's vertical rule as "|", alone or stuck to the word beside it ("|điệntửxã"): such a word
    /// reaches over the rule, and the grid finder takes a rule through a word for no table. The bars are taken out of
    /// recognized words (the box shrinks by their share of its letters) and words of bars only are dropped. Printed
    /// administrative text has no "|" of its own.
    /// </summary>
    internal static void RemoveRuleBars<T>(List<T> words, Func<T, (string Text, bool Recognized, double Left, double Right)> get,
        Func<T, string, double, double, T> with)
    {
        for (var i = words.Count - 1; i >= 0; i--)
        {
            var (text, recognized, left, right) = get(words[i]);
            if (!recognized || !text.Contains('|', StringComparison.Ordinal))
                continue;
            var trimmed = text.Replace("|", "", StringComparison.Ordinal).Trim();
            if (trimmed.Length == 0)
            {
                words.RemoveAt(i);
                continue;
            }
            var share = (right - left) / text.Length;
            var lead = text.Length - text.TrimStart('|', ' ').Length;
            var tail = text.Length - text.TrimEnd('|', ' ').Length;
            words[i] = with(words[i], trimmed, left + lead * share, right - tail * share);
        }
    }

    private static void RemoveRuleBars(List<TextWord> words) =>
        RemoveRuleBars(words, w => (w.Text, w.Recognized, w.Left, w.Right), (w, text, left, right) => w with { Text = text, Left = left, Right = right });

    /// <summary>
    /// A scanned page with no print: hardly any dark or coloured ink (the back of a sheet, where the other side only
    /// shows through in light grey).
    /// </summary>
    private bool IsBlankScan(int pageIndex)
    {
        using var bitmap = Render(pageIndex, annotations: false);
        return ScanRules.IsBlank(bitmap);
    }

    /// <summary>
    /// A page that shows nothing, its annotations included: every pixel is paper white. Stricter than
    /// <see cref="IsBlankScan"/>, as nothing was recognized here that could tell pale print from print showing through.
    /// </summary>
    private bool IsEmptyPage(int pageIndex)
    {
        using var bitmap = Render(pageIndex);
        return ScanRules.IsWhite(bitmap);
    }

    /// <summary>
    /// A seal or signature cut out of the scan (PNG): its coloured ink and the dark ink of no recognized word (a black
    /// signature), on transparent paper. <paramref name="after"/> are the scan's pixels with the recognized words painted out:
    /// where they differ from <paramref name="source"/> in neutral ink, a black word was, which stays text.
    /// </summary>
    /// <param name="paper">White paper instead of transparent.</param>
    private string? CropMark(SKBitmap page, SKColor[] source, SKColor[] after, PdfRectangle bounds, PageContent content, bool paper = false)
    {
        var scaleX = page.Width / content.Width;
        var scaleY = page.Height / content.Height;
        var rect = SKRectI.Round(new SKRect(
            (float)(bounds.Left * scaleX), (float)((content.Height - bounds.Top) * scaleY),
            (float)(bounds.Right * scaleX), (float)((content.Height - bounds.Bottom) * scaleY)));
        rect.Intersect(new SKRectI(0, 0, page.Width, page.Height));
        if (rect.Width < 4 || rect.Height < 4)
            return null;
        using var part = new SKBitmap(rect.Width, rect.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        var pixels = new SKColor[rect.Width * rect.Height];
        for (var y = 0; y < rect.Height; y++)
        {
            for (var x = 0; x < rect.Width; x++)
            {
                var at = (rect.Top + y) * page.Width + rect.Left + x;
                var c = source[at];
                var blackWord = after[at] != c && !ScanRules.IsColourInk(c);
                pixels[y * rect.Width + x] = ScanRules.IsInk(c) && !blackWord ? c : paper ? SKColors.White : SKColors.Transparent;
            }
        }
        part.Pixels = pixels;
        var path = NewMediaPath("png");
        using var image = SKImage.FromBitmap(part);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(path, data.ToArray());
        return path;
    }

    /// <summary>Rules and marks found in the pixels of a scanned page.</summary>
    private static class ScanRules
    {
        /// <summary>Shortest rule (points): the narrowest table column of a form ("STT") is wider.</summary>
        private const double MinLength = 18;

        /// <summary>Thickest rule (points); a thicker dark run is a filled box or a bold glyph.</summary>
        private const double MaxThickness = 4;

        /// <summary>Gap (pixels) a scan leaves in a printed rule that still continues it.</summary>
        private const int Gap = 2;

        /// <summary>Smallest seal or signature (points across).</summary>
        private const double MinMark = 28;

        /// <summary>Dark, neutral ink: rules and black print (a red seal's ring is not a table).</summary>
        internal static bool IsRuleInk(SKColor c) => Luma(c) < 150 && Chroma(c) < 70;

        /// <summary>Any ink: darker than paper, or clearly coloured.</summary>
        internal static bool IsInk(SKColor c) => Luma(c) < 170 || Chroma(c) >= 70 && Luma(c) < 235;

        /// <summary>Coloured ink: a red seal, a blue signature.</summary>
        private static bool IsColour(SKColor c) => Chroma(c) >= 70 && Luma(c) < 225;

        /// <summary>Ink with some colour in it (the pale edge of a seal's stroke too).</summary>
        internal static bool IsColourInk(SKColor c) => Chroma(c) >= 45;

        /// <summary>
        /// The horizontal and vertical rules of <paramref name="bitmap"/> (the page at <paramref name="width"/> ×
        /// <paramref name="height"/> points), in points with y up from the bottom of the page.
        /// </summary>
        public static List<Rule> Find(SKBitmap bitmap, double width, double height)
        {
            var w = bitmap.Width;
            var h = bitmap.Height;
            if (w < 16 || h < 16)
                return [];
            var pixels = bitmap.Pixels;
            var dark = new bool[w * h];
            for (var i = 0; i < dark.Length; i++)
                dark[i] = IsRuleInk(pixels[i]);
            var (inkAcross, inkDown) = WithHairlines(pixels, dark, w, h);
            var scaleX = w / width;
            var scaleY = h / height;
            var result = new List<Rule>();
            foreach (var (across, start, end, thickness, first, last) in Lines(inkAcross, w, h, horizontal: true, (int)Math.Ceiling(MinLength * scaleX), MaxThickness * scaleY))
            {
                if (IsPrint(inkAcross, w, h, start, end, first, last, thickness))
                    continue;
                result.Add(new Rule(true, height - (across + 0.5) / scaleY, start / scaleX, (end + 1) / scaleX, Math.Max(0.25, thickness / scaleY), "#000000", false));
            }
            foreach (var (across, start, end, thickness, _, _) in Lines(inkDown, w, h, horizontal: false, (int)Math.Ceiling(MinLength * scaleY), MaxThickness * scaleX))
                result.Add(new Rule(false, (across + 0.5) / scaleX, height - (end + 1) / scaleY, height - start / scaleY, Math.Max(0.25, thickness / scaleX), "#000000", false));
            return result;
        }

        /// <summary>Lightest ink of a hairline, and how much lighter the paper on both sides of it is.</summary>
        private const float HairlineLuma = 230, HairlineContrast = 25;

        /// <summary>
        /// <paramref name="dark"/> with the hairlines across, and with those down the page. A rule one pixel wide in the
        /// picture (a screenshot of a table) is half a pixel at the size rules are looked for: grey, not dark, and seven
        /// of a schedule's thirteen columns were lost (TG8d). Such ink counts where the paper is clearly lighter two
        /// pixels away on both sides.
        /// </summary>
        private static (bool[] Across, bool[] Down) WithHairlines(SKColor[] pixels, bool[] dark, int w, int h)
        {
            var luma = new float[pixels.Length];
            for (var i = 0; i < luma.Length; i++)
                luma[i] = (float)Luma(pixels[i]);
            var (across, down) = ((bool[])dark.Clone(), (bool[])dark.Clone());
            for (var y = 2; y < h - 2; y++)
            {
                for (var x = 2; x < w - 2; x++)
                {
                    var i = y * w + x;
                    if (dark[i] || luma[i] >= HairlineLuma || IsColourInk(pixels[i]))
                        continue;
                    var paper = luma[i] + HairlineContrast;
                    across[i] = luma[i - 2 * w] >= paper && luma[i + 2 * w] >= paper;
                    down[i] = luma[i - 2] >= paper && luma[i + 2] >= paper;
                }
            }
            return (across, down);
        }

        /// <summary>More than this share of a horizontal run with letters standing on it or hanging from it is print.</summary>
        private const double MaxAttached = 0.15;

        /// <summary>
        /// The horizontal run is the feet (or the tops) of a line of print, not a rule: the serifs of scanned letters run
        /// into each other, and decrees scanned at a low resolution got a rule under a hundred of their paragraphs (TG6).
        /// Over a rule's whole length the ink is as high as the rule; over letters it rises with every stem.
        /// </summary>
        private static bool IsPrint(bool[] dark, int w, int h, int start, int end, int first, int last, double thickness)
        {
            var (inked, attached) = (0, 0);
            for (var x = start; x <= end; x++)
            {
                var y = first;
                while (y <= last && !dark[y * w + x])
                    y++;
                if (y > last)
                    continue;
                var (top, bottom) = (y, y);
                while (top > 0 && dark[(top - 1) * w + x])
                    top--;
                while (bottom < h - 1 && dark[(bottom + 1) * w + x])
                    bottom++;
                inked++;
                if (bottom - top + 1 > 1.5 * thickness + 2)
                    attached++;
            }
            return attached > MaxAttached * inked;
        }

        /// <summary>
        /// Lines along one direction: runs of dark pixels at least <paramref name="minLength"/> long (gaps of
        /// <see cref="Gap"/> pixels allowed), joined with the overlapping runs of the next pixel rows. Each line gives its
        /// position across (mean, pixels), its extent along, its mean thickness and the first and last pixel row it lies on.
        /// </summary>
        private static List<(double Across, int Start, int End, double Thickness, int First, int Last)> Lines(bool[] dark, int w, int h, bool horizontal,
            int minLength, double maxThickness)
        {
            var (length, count) = horizontal ? (w, h) : (h, w);
            bool At(int along, int across) => horizontal ? dark[across * w + along] : dark[along * w + across];

            // Runs per pixel row (column), and a union of the runs that overlap from one row to the next.
            var runs = new List<(int Across, int Start, int End, int Ink)>();
            var previous = new List<int>();
            var parent = new List<int>();
            int Find(int i)
            {
                while (parent[i] != i)
                    i = parent[i] = parent[parent[i]];
                return i;
            }
            for (var across = 0; across < count; across++)
            {
                var current = new List<int>();
                var along = 0;
                while (along < length)
                {
                    if (!At(along, across))
                    {
                        along++;
                        continue;
                    }
                    var start = along;
                    var ink = 0;
                    var last = along;
                    while (along < length && along - last <= Gap + 1)
                    {
                        if (At(along, across))
                        {
                            ink++;
                            last = along;
                        }
                        along++;
                    }
                    if (last - start + 1 >= minLength && runs.Count < 200_000)
                    {
                        runs.Add((across, start, last, ink));
                        parent.Add(runs.Count - 1);
                        current.Add(runs.Count - 1);
                        foreach (var p in previous)
                        {
                            if (runs[p].Start <= last + Gap && runs[p].End >= start - Gap)
                                parent[Find(p)] = Find(runs.Count - 1);
                        }
                    }
                }
                previous = current;
            }

            var result = new List<(double Across, int Start, int End, double Thickness, int First, int Last)>();
            foreach (var group in Enumerable.Range(0, runs.Count).GroupBy(Find))
            {
                var parts = group.Select(i => runs[i]).ToList();
                var start = parts.Min(r => r.Start);
                var end = parts.Max(r => r.End);
                var span = end - start + 1;
                var ink = parts.Sum(r => (double)r.Ink);
                var thickness = ink / span;
                var (first, last) = (parts.Min(r => r.Across), parts.Max(r => r.Across));
                var rows = last - first + 1;
                // A thick run is a filled box; rows far beyond the thickness are a block of print, not a turned rule.
                if (thickness > maxThickness || rows > 1.5 * thickness + 0.03 * span + 3)
                    continue;
                var across = parts.Sum(r => r.Across * (double)r.Ink) / ink;
                result.Add((across, start, end, thickness, first, last));
            }
            return result;
        }

        /// <summary>
        /// Seals and signatures left in colour on <paramref name="bitmap"/> once the words are painted out: boxes (in
        /// points) of the clusters of coloured ink at least <see cref="MinMark"/> across.
        /// </summary>
        public static List<PdfRectangle> Marks(SKBitmap bitmap, double width, double height)
        {
            const int pad = Cell;
            var (scaleX, scaleY) = (bitmap.Width / width, bitmap.Height / height);
            var result = new List<PdfRectangle>();
            foreach (var (box, ink) in Clusters(bitmap.Pixels, bitmap.Width, bitmap.Height, IsColour))
            {
                var (boxWidth, boxHeight) = (box.Width / scaleX, box.Height / scaleY);
                // Big enough, and enough ink for its size (not a coloured hairline or a few specks).
                if (Math.Max(boxWidth, boxHeight) < MinMark || Math.Min(boxWidth, boxHeight) < MinMark / 4
                    || ink < 0.01 * box.Width * box.Height)
                    continue;
                result.Add(new PdfRectangle(
                    Math.Max(0, (box.Left - pad) / scaleX), Math.Max(0, height - (box.Bottom + pad) / scaleY),
                    Math.Min(width, (box.Right + pad) / scaleX), Math.Min(height, height - (box.Top - pad) / scaleY)));
            }
            return result;
        }

        /// <summary>Largest black mark (points across): a signature with a long last stroke.</summary>
        private const double MaxBlackMark = 330;

        /// <summary>Ink this close (points) to the paper's edge is the scanner's: a shadow, a punched hole.</summary>
        private const double PaperEdge = 12;

        /// <summary>
        /// The black drawings left on <paramref name="bitmap"/> once the words are painted out and <paramref name="rules"/>
        /// passed over: the national emblem, a seal or signature of a black-and-white scan. Boxes in points.
        /// </summary>
        public static List<PdfRectangle> BlackMarks(SKBitmap bitmap, double width, double height, List<Rule> rules)
        {
            var (w, h) = (bitmap.Width, bitmap.Height);
            var (scaleX, scaleY) = (w / width, h / height);
            var pixels = bitmap.Pixels;
            foreach (var rule in rules)
            {
                // A rule leans by up to a hundredth of its length.
                var (reachX, reachY) = rule.Horizontal ? (1.0, rule.Thickness + 0.01 * rule.Length + 1) : (rule.Thickness + 0.01 * rule.Length + 1, 1.0);
                var (left, right) = rule.Horizontal ? (rule.Start, rule.End) : (rule.Position, rule.Position);
                var (bottom, top) = rule.Horizontal ? (rule.Position, rule.Position) : (rule.Start, rule.End);
                for (var y = Math.Max(0, (int)((height - top - reachY) * scaleY)); y <= Math.Min(h - 1, (int)((height - bottom + reachY) * scaleY)); y++)
                {
                    for (var x = Math.Max(0, (int)((left - reachX) * scaleX)); x <= Math.Min(w - 1, (int)((right + reachX) * scaleX)); x++)
                        pixels[y * w + x] = SKColors.White;
                }
            }
            var result = new List<PdfRectangle>();
            foreach (var (box, ink) in Clusters(pixels, w, h, IsRuleInk))
            {
                var bounds = new PdfRectangle(box.Left / scaleX, height - box.Bottom / scaleY, box.Right / scaleX, height - box.Top / scaleY);
                if (Math.Min(bounds.Width, bounds.Height) < MinMark || Math.Max(bounds.Width, bounds.Height) > MaxBlackMark
                    || ink < 0.03 * box.Width * box.Height
                    || bounds.Left < PaperEdge || bounds.Bottom < PaperEdge || bounds.Right > width - PaperEdge || bounds.Top > height - PaperEdge)
                    continue;
                result.Add(bounds);
            }
            return result;
        }

        /// <summary>Side (pixels) of the squares ink is counted in to find its clusters.</summary>
        private const int Cell = 8;

        /// <summary>
        /// The clusters of the ink <paramref name="counts"/> takes: squares with some of it, joined with their neighbours
        /// two squares around (a seal's ring and the text inside it, the strokes of a signature).
        /// </summary>
        private static List<(SKRectI Box, int Ink)> Clusters(SKColor[] pixels, int w, int h, Func<SKColor, bool> counts)
        {
            var cw = (w + Cell - 1) / Cell;
            var ch = (h + Cell - 1) / Cell;
            var ink = new int[cw * ch];
            for (var y = 0; y < h; y++)
            {
                for (var x = 0; x < w; x++)
                {
                    if (counts(pixels[y * w + x]))
                        ink[y / Cell * cw + x / Cell]++;
                }
            }
            var marked = ink.Select(n => n >= 3).ToArray();
            var seen = new bool[marked.Length];
            var result = new List<(SKRectI, int)>();
            var stack = new Stack<int>();
            for (var i = 0; i < marked.Length; i++)
            {
                if (!marked[i] || seen[i])
                    continue;
                int x0 = i % cw, x1 = x0, y0 = i / cw, y1 = y0, total = 0;
                seen[i] = true;
                stack.Push(i);
                while (stack.Count > 0)
                {
                    var j = stack.Pop();
                    int jx = j % cw, jy = j / cw;
                    (x0, x1, y0, y1) = (Math.Min(x0, jx), Math.Max(x1, jx), Math.Min(y0, jy), Math.Max(y1, jy));
                    total += ink[j];
                    for (var dy = -2; dy <= 2; dy++)
                    {
                        for (var dx = -2; dx <= 2; dx++)
                        {
                            int nx = jx + dx, ny = jy + dy;
                            if (nx < 0 || ny < 0 || nx >= cw || ny >= ch)
                                continue;
                            var n = ny * cw + nx;
                            if (marked[n] && !seen[n])
                            {
                                seen[n] = true;
                                stack.Push(n);
                            }
                        }
                    }
                }
                result.Add((new SKRectI(x0 * Cell, y0 * Cell, (x1 + 1) * Cell, (y1 + 1) * Cell), total));
            }
            return result;
        }

        /// <summary>A seal across black print is at least and at most this large (points): a round seal is 36 mm, its half on a sheet's edge narrower.</summary>
        private const double MinSeal = 30, MaxSeal = 170;

        /// <summary>
        /// Takes the red ink of the seals off <paramref name="bitmap"/> (a page at <paramref name="dpi"/>) where black print
        /// runs through them, and says whether there was any. Print in red alone stays: a red heading has no black in it,
        /// and is wider than a seal.
        /// </summary>
        public static bool RemoveSeals(SKBitmap bitmap, double dpi)
        {
            static bool Red(SKColor c, int by) => c.Red - Math.Max(c.Green, c.Blue) >= by;
            var (w, h) = (bitmap.Width, bitmap.Height);
            var pixels = bitmap.Pixels;
            var removed = false;
            foreach (var (box, ink) in Clusters(pixels, w, h, c => IsColour(c) && Red(c, 50)))
            {
                var (boxWidth, boxHeight) = (box.Width * 72 / dpi, box.Height * 72 / dpi);
                if (Math.Min(boxWidth, boxHeight) < MinSeal || Math.Max(boxWidth, boxHeight) > MaxSeal)
                    continue;
                var area = SKRectI.Intersect(SKRectI.Inflate(box, Cell, Cell), new SKRectI(0, 0, w, h));
                var black = 0;
                for (var y = area.Top; y < area.Bottom; y++)
                {
                    for (var x = area.Left; x < area.Right; x++)
                    {
                        if (pixels[y * w + x] is var c && Luma(c) < 110 && Chroma(c) < 40)
                            black++;
                    }
                }
                if (black < 0.05 * ink)
                    continue;
                for (var y = area.Top; y < area.Bottom; y++)
                {
                    for (var x = area.Left; x < area.Right; x++)
                    {
                        // Its red says how much black lies under the seal's ink: little is paper, much is print.
                        if (pixels[y * w + x] is var c && Red(c, 25))
                            pixels[y * w + x] = c.Red > 150 ? SKColors.White : new SKColor(c.Red, c.Red, c.Red);
                    }
                }
                removed = true;
            }
            if (removed)
                bitmap.Pixels = pixels;
            return removed;
        }

        /// <summary>Radius (points) of the outer ring of an office's round seal: 36 to 42 mm across, more on an enlarged copy.</summary>
        private const int MinSealRadius = 40, MaxSealRadius = 63;

        /// <summary>
        /// Points (of 192) a ring needs: two for each of its 96 places with ink, one less for each without any near and
        /// for each with some just outside it. Six seals across titles and a signature had 156 to 181, a grey logo 79.
        /// </summary>
        private const int MinSealScore = 110;

        /// <summary>
        /// The seals stamped over an appendix's title have their centre in this top part of the page. A seal over a signature
        /// lies lower and is left alone: Tesseract reads the signer's title through it, and lost a word of it with the seal.
        /// </summary>
        private const double SealsWithin = 0.2;

        /// <summary>
        /// The round seals over the title of a black-and-white scan (centre and radius in pixels): a ring dark nearly all the
        /// way round with mostly paper just outside it. Print around it may run into the ring on one side.
        /// </summary>
        public static List<(double X, double Y, double Radius)> BlackSeals(SKBitmap bitmap, double dpi)
        {
            const int Samples = 96, Outside = 5;
            // The page in squares of a point: those with some ink, and those next to one (a ring is not quite round).
            var side = dpi / 72;
            var (w, h) = ((int)(bitmap.Width / side), (int)(bitmap.Height / side));
            var margin = MaxSealRadius + Outside + 1;
            if (w <= 2 * margin || h <= 2 * margin)
                return [];
            var pixels = bitmap.Pixels;
            var counts = new int[w * h];
            for (var y = 0; y < bitmap.Height; y++)
            {
                var row = Math.Min(h - 1, (int)(y / side)) * w;
                var line = y * bitmap.Width;
                for (var x = 0; x < bitmap.Width; x++)
                {
                    if (IsRuleInk(pixels[line + x]))
                        counts[row + Math.Min(w - 1, (int)(x / side))]++;
                }
            }
            var enough = (int)Math.Ceiling(0.25 * side * side);
            var ink = counts.Select(c => c >= enough).ToArray();
            var near = new bool[ink.Length];
            for (var y = 1; y < h - 1; y++)
            {
                for (var x = 1; x < w - 1; x++)
                {
                    if (!ink[y * w + x])
                        continue;
                    for (var dy = -1; dy <= 1; dy++)
                        near.AsSpan((y + dy) * w + x - 1, 3).Fill(true);
                }
            }

            // Every second place and radius first (what lies near a ring covers the ones between), then around those found.
            var found = new List<(int X, int Y, int Radius, int Score)>();
            var (on, off) = (new int[Samples], new int[Samples]);
            for (var radius = MinSealRadius; radius <= MaxSealRadius; radius += 2)
            {
                Steps(radius);
                for (var y = margin; y < Math.Min(h - margin, SealsWithin * h); y += 2)
                {
                    for (var x = margin; x < w - margin; x += 2)
                    {
                        if (Score(x, y) is { } score)
                            found.Add((x, y, radius, score));
                    }
                }
            }
            foreach (var (x, y, radius, _) in found.OrderByDescending(f => f.Score).Take(20).ToList())
            {
                foreach (var r in new[] { radius - 1, radius + 1 })
                {
                    Steps(r);
                    for (var at = 0; at < 9; at++)
                    {
                        if (Score(x + at % 3 - 1, y + at / 3 - 1) is { } score)
                            found.Add((x + at % 3 - 1, y + at / 3 - 1, r, score));
                    }
                }
            }

            void Steps(int radius)
            {
                for (var i = 0; i < Samples; i++)
                {
                    // Spread around the ring (37 has no factor in common with 96), so that most places fail early.
                    var (sin, cos) = Math.SinCos(2 * Math.PI * (i * 37 % Samples) / Samples);
                    on[i] = (int)Math.Round(radius * sin) * w + (int)Math.Round(radius * cos);
                    off[i] = (int)Math.Round((radius + Outside) * sin) * w + (int)Math.Round((radius + Outside) * cos);
                }
            }

            // Measured alike on the ring and outside it, as dense print is dark along any circle.
            int? Score(int x, int y)
            {
                var at = y * w + x;
                var missed = 0;
                foreach (var step in on)
                {
                    if (!near[at + step] && ++missed > Samples * 15 / 100)
                        return null;
                }
                var outside = off.Count(step => near[at + step]);
                return outside <= Samples * 55 / 100 ? on.Count(step => ink[at + step]) * 2 - missed - outside : null;
            }

            var seals = new List<(double X, double Y, double Radius)>();
            foreach (var (x, y, radius, _) in found.Where(f => f.Score >= MinSealScore).OrderByDescending(f => f.Score))
            {
                var center = (X: (x + 0.5) * side, Y: (y + 0.5) * side);
                if (seals.All(s => Math.Pow(s.X - center.X, 2) + Math.Pow(s.Y - center.Y, 2) > s.Radius * s.Radius))
                    seals.Add((center.X, center.Y, (radius + 4) * side));
            }
            return seals;
        }

        /// <summary>
        /// Paints the black seals out of <paramref name="bitmap"/>. Tesseract took a seal and the title that starts under it
        /// for one picture and left out the title's lines; now it reads them from where they come out of the seal.
        /// </summary>
        public static bool RemoveBlackSeals(SKBitmap bitmap, double dpi)
        {
            var seals = BlackSeals(bitmap, dpi);
            if (seals.Count == 0)
                return false;
            using var canvas = new SKCanvas(bitmap);
            using var paper = new SKPaint { Color = SKColors.White };
            foreach (var (x, y, radius) in seals)
                canvas.DrawCircle((float)x, (float)y, (float)radius, paper);
            return true;
        }

        /// <summary>Less than this share of the page in print is a blank page: a page number alone is more.</summary>
        private const double BlankShare = 0.0004;

        /// <summary>The page has almost no print: dark ink (Luma below 110) or coloured ink.</summary>
        public static bool IsBlank(SKBitmap bitmap)
        {
            var pixels = bitmap.Pixels;
            var print = 0;
            foreach (var c in pixels)
            {
                if (Luma(c) < 110 || IsColour(c) && Luma(c) < 180)
                    print++;
            }
            return print < BlankShare * pixels.Length;
        }

        /// <summary>No pixel is darker than the paper, but for rounding.</summary>
        public static bool IsWhite(SKBitmap bitmap) =>
            bitmap.Pixels.All(c => Math.Min(c.Red, Math.Min(c.Green, c.Blue)) >= 252);

        private static int Luma(SKColor c) => (299 * c.Red + 587 * c.Green + 114 * c.Blue) / 1000;

        private static int Chroma(SKColor c) => Math.Max(c.Red, Math.Max(c.Green, c.Blue)) - Math.Min(c.Red, Math.Min(c.Green, c.Blue));
    }
}
