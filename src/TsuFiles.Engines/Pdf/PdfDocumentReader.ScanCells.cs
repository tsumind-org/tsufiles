// The cells of the ruled tables on a scanned page, for text recognition (TesseractConverter).
//
// Tesseract reads a page in lines across its whole width: in a table it took the words of two or three cells for one
// line ("thông tin | khoản 7 Điều | Riêng"), set them all on one baseline and misread the rules between them as
// letters. The same grid finder that makes the Word table (ScanRules, CellsOf) gives the cells, and each is read alone.

using SkiaSharp;
using UglyToad.PdfPig.Core;

namespace TsuFiles.Engines.Pdf;

internal sealed partial class PdfDocumentReader
{
    /// <summary>
    /// The boxes (pixels, up to the middle of the rules around them) of the table cells on <paramref name="picture"/>, a
    /// page scanned at <paramref name="dpi"/>: one list per table, row by row. Empty without ruled tables. A stamp's frame
    /// standing alone (<see cref="StampFrames"/>) is a table of one cell: read with the page, its lines run into the title beside it.
    /// </summary>
    internal static List<List<SKRectI>> ScanCells(SKBitmap picture, double dpi)
    {
        var (width, height) = (picture.Width * 72 / dpi, picture.Height * 72 / dpi);
        // The reader looks for rules at RenderDpi; the same size here gives the same tables there.
        var scale = RenderDpi / dpi;
        using var smaller = scale < 0.95
            ? picture.Resize(new SKImageInfo(Math.Max(1, (int)Math.Round(picture.Width * scale)), Math.Max(1, (int)Math.Round(picture.Height * scale))),
                new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear))
            : null;
        var rules = WithoutStreaks(JoinRules(ScanRules.Find(smaller ?? picture, width, height)));

        var tables = new List<PdfRectangle>();
        var result = new List<List<SKRectI>>();
        foreach (var group in Grids(rules).OrderByDescending(g => Area(Extent(g))))
        {
            var extent = Extent(group);
            if (tables.Any(t => Overlaps(t, extent)) || CellsOf(group, scan: true) is not { } grid)
                continue;
            tables.Add(extent);
            result.Add([.. grid.Cells.OrderBy(c => c.Row).ThenBy(c => c.Column).Select(c => Pixels(c.Bounds))]);
        }
        foreach (var stamp in StampFrames(FreeFrames(rules)).Where(s => !tables.Any(t => Overlaps(t, s))))
        {
            tables.Add(stamp);
            result.Add([Pixels(stamp)]);
        }
        return result;

        SKRectI Pixels(PdfRectangle box) => SKRectI.Intersect(new SKRectI(0, 0, picture.Width, picture.Height), new SKRectI(
            (int)Math.Round(box.Left * dpi / 72), (int)Math.Round((height - box.Top) * dpi / 72),
            (int)Math.Round(box.Right * dpi / 72), (int)Math.Round((height - box.Bottom) * dpi / 72)));
    }
}
