// The number and the day stamped on a signed document, as words of its text, for PdfDocumentReader (TG7).
//
// Signing tools leave "Số:        /TM-UBND" and "ngày      tháng 12 năm 2026" as they are and write the number and the
// day over the blanks as fields. As pictures floating over the text they could not be found or edited, and sat beside
// their line where Word sets it a little higher or lower than the PDF. A field whose appearance is only text
// (PdfStampedText) that stands clear of the page's words joins them, on the line it was stamped on.

using UglyToad.PdfPig;
using UglyToad.PdfPig.Annotations;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;

namespace TsuFiles.Engines.Pdf;

internal sealed partial class PdfDocumentReader
{
    /// <summary>Reads the fields of the open document; null where none are looked for.</summary>
    private PdfStampedText? _stamps;

    /// <summary>
    /// Adds the stamped words of <paramref name="page"/> to <paramref name="words"/>; returns the places of the fields they
    /// come from in the page's list of annotations (they are no pictures any more).
    /// </summary>
    private HashSet<int> AddStamps(Page page, List<TextWord> words)
    {
        var taken = new HashSet<int>();
        List<Annotation> annotations;
        try
        {
            annotations = page.GetAnnotations().ToList();
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or NullReferenceException or InvalidCastException)
        {
            return taken;
        }
        if (!annotations.Any(a => a.Type == AnnotationType.Widget && PdfStampedText.IsDrawn(a)) || _stamps?.Read(page, annotations) is not { } read)
            return taken;

        var stamps = StampWords(read.Pdf);
        var pictures = read.Pictures.Select(i => Upright(annotations[i].Rectangle)).ToList();
        var printed = words.ToList();
        var all = stamps.ToList();
        foreach (var i in read.Text.Order())
        {
            var field = Upright(annotations[i].Rectangle);
            var inside = all.Where(w => Inside(field, Center(w))).ToList();
            // Over the page's own words it is a stamp, not a blank filled in; on a seal it is part of that picture.
            if (inside.Count == 0 || inside.Any(s => printed.Any(w => Covers(s, w)) || pictures.Any(p => Touches(s, p))))
                continue;
            // Fields reach over each other: a word is read once.
            words.AddRange(inside.Where(stamps.Contains).Select(s => OnItsLine(s, printed)));
            stamps.RemoveAll(inside.Contains);
            taken.Add(i);
        }
        return taken;

        static bool Touches(TextWord w, PdfRectangle p) => w.Left < p.Right && w.Right > p.Left && w.Bottom < p.Top && w.Top > p.Bottom;

        static PdfPoint Center(TextWord w) => new((w.Left + w.Right) / 2, (w.Top + w.Bottom) / 2);

        static bool Covers(TextWord a, TextWord b) =>
            Math.Min(a.Right, b.Right) - Math.Max(a.Left, b.Left) > 0.3 * Math.Min(a.Size, b.Size)
            && Math.Min(a.Top, b.Top) - Math.Max(a.Bottom, b.Bottom) > 0.3 * Math.Min(a.Size, b.Size);
    }

    /// <summary>
    /// A stamped word on the baseline of the printed line it stands on, in that line's size when it is about the same: the
    /// tools set it a point or two off, and a line would come out higher than the others.
    /// </summary>
    private static TextWord OnItsLine(TextWord stamp, List<TextWord> printed)
    {
        static double Gap(TextWord a, TextWord b) => Math.Max(b.Left - a.Right, a.Left - b.Right);
        var near = printed.Where(w => Math.Abs(w.Baseline - stamp.Baseline) <= 0.6 * w.Size && Gap(stamp, w) <= 8 * w.Size)
            .MinBy(w => Gap(stamp, w));
        if (near is null)
            return stamp;
        var move = near.Baseline - stamp.Baseline;
        var moved = stamp with { Top = stamp.Top + move, Bottom = stamp.Bottom + move, Baseline = near.Baseline };
        return Math.Abs(near.Size - stamp.Size) <= 1.5
            ? moved with { Size = near.Size, Format = moved.Format with { Size = near.Format.Size, Font = near.Format.Font } }
            : moved;
    }

    /// <summary>The words of the small PDF that draws a page's fields.</summary>
    private List<TextWord> StampWords(byte[] stamped)
    {
        try
        {
            using var pdf = PdfDocument.Open(stamped, new ParsingOptions { UseLenientParsing = true, SkipMissingFonts = true });
            var page = pdf.GetPage(1);
            return page.Letters.Count > 0 ? PageWords(page) : [];
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not OutOfMemoryException)
        {
            return []; // the stamps stay pictures
        }
    }
}
