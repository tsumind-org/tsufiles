// Black drawings on a scanned page: what is print by its colour but not text (PDF scan → Word, TG6).
//
//  * Stamps: a small frame of its own beside the title ("CÔNG VĂN ĐẾN / Số / Ngày" with a handwritten number). Tesseract
//    read its lines into the title next to it, so it is read alone (ScanCells, TableCellPictures) and goes into the
//    document as the picture it is.
//  * Diagrams: a frame with frames of their own inside it, each standing free of the others (the layout sketches in a
//    decree's appendix). Its few words scattered over the page said nothing, and its outer frame became a table.
//  * The national emblem, a black seal or signature: ink left once the words and rules are taken out (BlackMarks).

using System.Globalization;
using System.Text;
using SkiaSharp;
using UglyToad.PdfPig.Core;

namespace TsuFiles.Engines.Pdf;

internal sealed partial class PdfDocumentReader
{
    /// <summary>How far (points) the ends of a frame's rules may lie from its corners: a stamp leans, and a scan breaks corners.</summary>
    private const double CornerTolerance = 5;

    /// <summary>A stamp's frame is at least and at most this large (points).</summary>
    private const double MinStampWidth = 60, MaxStampWidth = 200, MinStampHeight = 28, MaxStampHeight = 90;

    /// <summary>A frame with this many free frames inside it is a diagram.</summary>
    private const int MinDiagramFrames = 4;

    /// <summary>More words than this in a frame are a form or a page with a border: its text stays text.</summary>
    private const int MaxDiagramWords = 60, MaxStampWords = 20;

    /// <summary>
    /// More rules than this are a pattern or a picture made to keep the reader busy, not frames: every pair is compared
    /// against every upright rule, which took 26 s for the 8,600 dashes of one A4 page.
    /// </summary>
    private const int MaxFrameRules = 2000;

    /// <summary>
    /// The frames that stand alone: four rules that all end at the corners. A table's cells have none, as the rules around
    /// them go on; a table's own outline is one.
    /// </summary>
    private static List<PdfRectangle> FreeFrames(List<Rule> rules)
    {
        if (rules.Count > MaxFrameRules)
            return [];
        static bool Near(double a, double b) => Math.Abs(a - b) <= CornerTolerance;
        var vertical = rules.Where(r => !r.Horizontal).ToList();
        var horizontal = rules.Where(r => r.Horizontal).ToList();
        var frames = new List<PdfRectangle>();
        foreach (var top in horizontal)
        {
            // The nearest rule below that closes the frame.
            foreach (var bottom in horizontal.Where(r => r.Position < top.Position - 2 * CornerTolerance && Near(r.Start, top.Start) && Near(r.End, top.End))
                         .OrderByDescending(r => r.Position))
            {
                bool Side(Rule r, double x) => Near(r.Position, x) && Near(r.Start, bottom.Position) && Near(r.End, top.Position);
                if (!vertical.Any(r => Side(r, top.Start)) || !vertical.Any(r => Side(r, top.End)))
                    continue;
                frames.Add(new PdfRectangle(Math.Min(top.Start, bottom.Start), bottom.Position, Math.Max(top.End, bottom.End), top.Position));
                break;
            }
        }
        return frames;
    }

    private static bool Holds(PdfRectangle outer, PdfRectangle inner) => Area(inner) < 0.9 * Area(outer) && Intersection(outer, inner) >= 0.95 * Area(inner);

    /// <summary>The outermost frames with at least <see cref="MinDiagramFrames"/> free frames beside each other in them.</summary>
    private static List<PdfRectangle> Diagrams(List<PdfRectangle> frames)
    {
        var found = new List<PdfRectangle>();
        foreach (var frame in frames.OrderByDescending(Area))
        {
            if (found.Any(f => Holds(f, frame)))
                continue;
            var apart = new List<PdfRectangle>();
            foreach (var inner in frames.Where(f => Holds(frame, f)).OrderBy(Area))
            {
                if (apart.All(a => Intersection(a, inner) <= 0))
                    apart.Add(inner);
            }
            if (apart.Count >= MinDiagramFrames)
                found.Add(frame);
        }
        return found;
    }

    private static bool HasStampSize(PdfRectangle box) =>
        box.Width is >= MinStampWidth and <= MaxStampWidth && box.Height is >= MinStampHeight and <= MaxStampHeight;

    /// <summary>The frames of a stamp's size that stand alone on the page, in no other frame.</summary>
    private static List<PdfRectangle> StampFrames(List<PdfRectangle> frames) =>
        frames.Where(f => HasStampSize(f) && !frames.Any(o => Holds(o, f))).ToList();

    /// <summary>
    /// The words are those of an arrival stamp: "ĐẾN", or the date or time filled in by hand, of which Tesseract often reads
    /// the one printed word. Any other small frame (a note to the reader) keeps its text.
    /// </summary>
    private static bool ReadsLikeStamp(IReadOnlyCollection<TextWord> words)
    {
        if (words.Count is 0 or > MaxStampWords)
            return false;
        var text = words.Select(w => Unaccented(w.Text)).ToHashSet();
        return text.Contains("den") || text.Contains("ngay") || text.Contains("gio");
    }

    /// <summary>The letters of a word in lower case without their accents ("ĐẾN:" → "den").</summary>
    private static string Unaccented(string word) =>
        string.Concat(word.ToLowerInvariant().Replace('đ', 'd').Normalize(NormalizationForm.FormD)
            .Where(c => char.IsLetter(c) && CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark));

    /// <summary>
    /// Takes the diagrams and stamps out of a scanned page: their words and rules are removed from
    /// <paramref name="words"/> and <paramref name="rules"/>, their boxes returned.
    /// </summary>
    private static (List<PdfRectangle> Diagrams, List<PdfRectangle> Stamps) TakeFigures(List<Rule> rules, List<TextWord> words, PageContent page)
    {
        var frames = FreeFrames(JoinRules(rules));
        List<TextWord> In(PdfRectangle box) =>
            words.Where(w => Inside(box, new PdfPoint((w.Left + w.Right) / 2, (w.Bottom + w.Top) / 2))).ToList();
        var diagrams = Diagrams(frames).Where(f => In(f).Count <= MaxDiagramWords).ToList();
        // Mail is stamped on its first page, beside the heading.
        var stamps = page.Index > 0 ? [] : StampFrames(frames).Where(f => f.Bottom > page.Height / 2 && ReadsLikeStamp(In(f))).ToList();
        foreach (var box in diagrams.Concat(stamps))
        {
            var taken = In(box).ToHashSet();
            words.RemoveAll(taken.Contains);
            var around = Grown(box, CornerTolerance);
            rules.RemoveAll(r => r.Horizontal
                ? r.Position >= around.Bottom && r.Position <= around.Top && r.Start >= around.Left && r.End <= around.Right
                : r.Position >= around.Left && r.Position <= around.Right && r.Start >= around.Bottom && r.End <= around.Top);
        }
        return (diagrams, stamps);
    }

    private static PdfRectangle Grown(PdfRectangle box, double by) => new(box.Left - by, box.Bottom - by, box.Right + by, box.Top + by);

    private static PdfRectangle Union(PdfRectangle a, PdfRectangle b) =>
        new(Math.Min(a.Left, b.Left), Math.Min(a.Bottom, b.Bottom), Math.Max(a.Right, b.Right), Math.Max(a.Top, b.Top));
}
