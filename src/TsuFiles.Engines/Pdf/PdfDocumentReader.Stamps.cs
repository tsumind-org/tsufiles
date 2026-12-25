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
    /// <summary>The stamped words by page number; null until a page with fields is read.</summary>
    private Dictionary<int, List<TextWord>>? _stamps;

    /// <summary>
    /// Adds the stamped words of <paramref name="page"/> to <paramref name="words"/>; returns the rectangles of the fields
    /// they come from (they are no pictures any more).
    /// </summary>
    private List<PdfRectangle> AddStamps(Page page, List<TextWord> words)
    {
        List<PdfRectangle> fields;
        try
        {
            fields = page.GetAnnotations().Where(a => a.Type == AnnotationType.Widget && a.HasNormalAppearance).Select(a => a.Rectangle).ToList();
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or NullReferenceException or InvalidCastException)
        {
            return [];
        }
        if (fields.Count == 0)
            return [];
        _stamps ??= ReadStamps();
        if (!_stamps.TryGetValue(page.Number, out var stamps))
            return [];

        var taken = new List<PdfRectangle>();
        var printed = words.ToList();
        var all = stamps.ToList();
        foreach (var field in fields)
        {
            var inside = all.Where(w => Inside(field, Center(w))).ToList();
            // Over the page's own words it is a stamp, not a blank filled in.
            if (inside.Count == 0 || inside.Any(s => printed.Any(w => Covers(s, w))))
                continue;
            // Fields reach over each other: a word is read once.
            words.AddRange(inside.Where(stamps.Contains).Select(s => OnItsLine(s, printed)));
            stamps.RemoveAll(inside.Contains);
            taken.Add(field);
        }
        return taken;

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

    private Dictionary<int, List<TextWord>> ReadStamps()
    {
        var result = new Dictionary<int, List<TextWord>>();
        _pdfBytes ??= File.ReadAllBytes(_path);
        if (PdfStampedText.Extract(_pdfBytes) is not { } stamped)
            return result;
        try
        {
            using var pdf = PdfDocument.Open(stamped, new ParsingOptions { UseLenientParsing = true, SkipMissingFonts = true });
            foreach (var page in pdf.GetPages())
            {
                if (page.Letters.Count > 0)
                    result[page.Number] = PageWords(page);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not OutOfMemoryException)
        {
            result.Clear(); // the stamps stay pictures
        }
        return result;
    }
}
