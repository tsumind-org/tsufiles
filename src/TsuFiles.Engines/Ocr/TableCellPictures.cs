// Recognizing the ruled tables of a scanned page cell by cell (TesseractConverter).
//
// Read as a whole page, a table's rows become lines that run across its columns: words of neighbouring cells land on
// one baseline, columns are read into each other and rules come out as "|", "l" or "[". Here the tables are painted out
// of the picture Tesseract reads as a page, and every cell with print in it becomes a small picture of its own, the
// rules at its edges painted out and a margin of paper around it. One Tesseract run reads all cells of a page (a list
// of pictures, so the language data is loaded once); their invisible text is then laid over the cells they came from.

using PdfSharp.Drawing;
using PdfSharp.Pdf;
using SkiaSharp;
using TsuFiles.Engines.Pdf;

namespace TsuFiles.Engines.Ocr;

/// <summary>The pictures Tesseract reads for a page with tables or seals: the page without them, and one per table cell.</summary>
/// <param name="Page">The page with its tables and the seals over its print painted out (a name in the scratch folder).</param>
/// <param name="List">A text file naming the cells' pictures in order; Tesseract reads each as a page. Null without tables.</param>
/// <param name="Places">Where each cell's picture lies on the page (pixels of the page's picture).</param>
/// <param name="Width">The page picture's width in pixels.</param>
/// <param name="Height">The page picture's height in pixels.</param>
internal sealed record TableCellPictures(string Page, string? List, IReadOnlyList<SKRectI> Places, int Width, int Height)
{
    /// <summary>Paper around a cell's picture (points): Tesseract misses letters that touch the edge.</summary>
    private const double Margin = 5;

    /// <summary>
    /// How far (points) the rule along a cell's edge may lie from where the grid has it: the grid takes a rule's mean
    /// position, and over a table as wide as the page a turned scan's rule leaves it by a few points at either end.
    /// </summary>
    private const double EdgeBand = 3.5;

    /// <summary>Most pixels a rule's waves and blurred edge reach past the straight line through it.</summary>
    private const int Remnant = 4;

    /// <summary>More cells than this on one page are a drawing or graph paper, not a table to read cell by cell.</summary>
    private const int MaxCells = 600;

    /// <summary>
    /// Finds the tables on <paramref name="picture"/> (a page scanned at <paramref name="dpi"/>) and writes the pictures
    /// to read into <paramref name="folder"/>, their names starting with <paramref name="name"/>. Null when the page has
    /// no ruled table and no seal over its print, or the picture cannot be read here (Tesseract then reads it as it is).
    /// </summary>
    public static TableCellPictures? Write(string folder, string picture, string name, double dpi)
    {
        // Through a .NET stream: Skia opens a path with a handle that child processes inherit on Windows. The Tesseract
        // of another page, started at that moment, then held this picture open and it could not be deleted.
        using var source = File.OpenRead(Path.Combine(folder, picture));
        using var decoded = SKBitmap.Decode(source);
        if (decoded is null)
            return null;
        // See-through parts are white paper, as Tesseract reads them.
        using var bitmap = new SKBitmap(decoded.Width, decoded.Height, SKColorType.Rgba8888, SKAlphaType.Opaque);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.White);
            canvas.DrawBitmap(decoded, 0, 0);
        }
        // Tesseract takes a seal for a picture and leaves out the lines of print that run through it.
        var sealsRemoved = PdfDocumentReader.RemoveSeals(bitmap, dpi);
        var tables = PdfDocumentReader.ScanCells(bitmap, dpi);
        if (tables.Count == 0 || tables.Sum(t => t.Count) > MaxCells)
            return sealsRemoved ? WholePage() : null;

        var margin = (int)Math.Ceiling(Margin * dpi / 72);
        var band = (int)Math.Ceiling(EdgeBand * dpi / 72);
        var places = new List<SKRectI>();
        var names = new List<string>();
        var boxes = new List<SKPoint[]>();
        foreach (var cell in tables.SelectMany(t => t))
        {
            using var part = Cell(bitmap, cell, band, margin, (int)Math.Ceiling(dpi / 72 * 2), boxes);
            if (part is null)
                continue;
            var file = $"{name}-c{places.Count}.png";
            Save(part, Path.Combine(folder, file));
            names.Add(file);
            places.Add(SKRectI.Inflate(cell, band + margin, band + margin));
        }
        if (places.Count == 0)
            return sealsRemoved ? WholePage() : null;

        using (var canvas = new SKCanvas(bitmap))
        {
            using var paper = new SKPaint { Color = Paper(bitmap, tables.SelectMany(t => t).Aggregate(SKRectI.Union)), IsAntialias = false };
            foreach (var box in boxes)
            {
                using var outline = new SKPath();
                outline.AddPoly(box, close: true);
                canvas.DrawPath(outline, paper);
            }
        }
        Save(bitmap, Path.Combine(folder, name + "-page.png"));
        File.WriteAllLines(Path.Combine(folder, name + "-cells.txt"), names);
        return new TableCellPictures(name + "-page.png", name + "-cells.txt", places, bitmap.Width, bitmap.Height);

        TableCellPictures WholePage()
        {
            Save(bitmap, Path.Combine(folder, name + "-page.png"));
            return new TableCellPictures(name + "-page.png", null, [], bitmap.Width, bitmap.Height);
        }
    }

    /// <summary>
    /// The picture of one cell with a margin of paper, the rules around it and everything beyond them painted out. Null
    /// for a cell without print (fewer ink pixels than <paramref name="leastInk"/> squared: a full stop).
    /// </summary>
    /// <param name="boxes">Receives the cell's outline with its rules (pixels of the page), with print or without.</param>
    private static SKBitmap? Cell(SKBitmap page, SKRectI cell, int band, int margin, int leastInk, List<SKPoint[]> boxes)
    {
        var area = SKRectI.Inflate(cell, band, band);
        var (w, h) = (area.Width, area.Height);
        var paper = Paper(page, cell);
        var threshold = Luma(paper) - 50;
        var pixels = new SKColor[w * h];
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
                pixels[y * w + x] = area.Left + x is var px && area.Top + y is var py && px >= 0 && py >= 0 && px < page.Width && py < page.Height
                    ? page.GetPixel(px, py) : paper;
        }

        // (along, depth) runs from the cell's outside inwards for each of its edges.
        bool Dark(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && Luma(pixels[y * w + x]) < threshold;
        var top = FindEdge((along, depth) => Dark(along, depth), w, band);
        var bottom = FindEdge((along, depth) => Dark(along, h - 1 - depth), w, band);
        var left = FindEdge((along, depth) => Dark(depth, along), h, band);
        var right = FindEdge((along, depth) => Dark(w - 1 - depth, along), h, band);
        boxes.Add(
        [
            new SKPoint(area.Left + left.Outer(0), area.Top + top.Outer(0)),
            new SKPoint(area.Right - right.Outer(0), area.Top + top.Outer(1)),
            new SKPoint(area.Right - right.Outer(1), area.Bottom - bottom.Outer(1)),
            new SKPoint(area.Left + left.Outer(1), area.Bottom - bottom.Outer(0)),
        ]);

        // What a rule that is not quite straight leaves past the line: short runs of ink that start right at it. Longer
        // ones are print that touches the rule (the dot under "ị", the tail of "y") and stay.
        void Trim(int length, Edge edge, Func<int, int, int> at)
        {
            for (var along = 0; along < length; along++)
            {
                var inner = (int)Math.Ceiling(edge.Inner((double)along / Math.Max(1, length - 1)));
                var last = inner - 1;
                for (var depth = inner; depth < inner + 2 * Remnant && depth - last <= 2; depth++)
                {
                    if (at(along, depth) is >= 0 and var i && Luma(pixels[i]) < threshold + 25)
                        last = depth;
                }
                if (last - inner + 1 > Remnant)
                    continue;
                for (var depth = inner; depth <= last; depth++)
                    pixels[at(along, depth)] = paper;
            }
        }
        int At(int x, int y) => x >= 0 && y >= 0 && x < w && y < h ? y * w + x : -1;
        Trim(w, top, At);
        Trim(w, bottom, (along, depth) => At(along, h - 1 - depth));
        Trim(h, left, (along, depth) => At(depth, along));
        Trim(h, right, (along, depth) => At(w - 1 - depth, along));

        var ink = 0;
        for (var y = 0; y < h; y++)
        {
            var down = (double)y / Math.Max(1, h - 1);
            for (var x = 0; x < w; x++)
            {
                var across = (double)x / Math.Max(1, w - 1);
                if (y < top.Inner(across) || h - 1 - y < bottom.Inner(across) || x < left.Inner(down) || w - 1 - x < right.Inner(down))
                    pixels[y * w + x] = paper;
                else if (Luma(pixels[y * w + x]) < threshold)
                    ink++;
            }
        }
        if (ink < leastInk * leastInk)
            return null;

        using var inner = new SKBitmap(w, h, SKColorType.Rgba8888, SKAlphaType.Opaque) { Pixels = pixels };
        var result = new SKBitmap(w + 2 * margin, h + 2 * margin, SKColorType.Rgba8888, SKAlphaType.Opaque);
        using var canvas = new SKCanvas(result);
        canvas.Clear(paper);
        canvas.DrawBitmap(inner, margin, margin);
        return result;
    }

    /// <summary>
    /// The rule along one edge of a cell: its depth (pixels into the cell's area) at the start and the end of the edge,
    /// and how many pixels of it lie before and behind that line.
    /// </summary>
    private readonly record struct Edge(double Start, double End, int Before, int Behind)
    {
        /// <summary>The first depth inside the cell at <paramref name="along"/> (0 to 1).</summary>
        public double Inner(double along) => Start + (End - Start) * along + Behind + 1;

        /// <summary>The last depth outside the rule at <paramref name="along"/> (0 to 1).</summary>
        public float Outer(double along) => (float)(Start + (End - Start) * along - Before - 1);
    }

    /// <summary>
    /// Finds the rule along an edge that is <paramref name="length"/> pixels long: the straight line, level or leaning,
    /// within <paramref name="band"/> pixels of where the grid has the edge that covers the most ink. Without a rule (an
    /// open side) the edge is where the grid has it.
    /// </summary>
    /// <param name="dark">Ink at a place along the edge and a depth from outside the cell inwards.</param>
    private static Edge FindEdge(Func<int, int, bool> dark, int length, int band)
    {
        const int samples = 96;
        double Covered(double start, double end)
        {
            var hits = 0;
            for (var i = 0; i < samples; i++)
            {
                // Not the corners, where the other rules cross.
                var along = 0.04 + 0.92 * i / (samples - 1);
                if (dark((int)(along * (length - 1)), (int)Math.Round(start + (end - start) * along)))
                    hits++;
            }
            return (double)hits / samples;
        }

        var (best, from, to) = (0.0, (double)band, (double)band);
        for (var start = 0; start <= 2 * band; start++)
        {
            for (var end = 0; end <= 2 * band; end++)
            {
                var covered = Covered(start, end);
                // Of lines that cover as much, the one nearest to the grid's.
                if (covered > best + 0.005 || covered > best - 0.005 && Math.Abs(start - band) + Math.Abs(end - band) < Math.Abs(from - band) + Math.Abs(to - band))
                    (best, from, to) = (Math.Max(best, covered), start, end);
            }
        }
        if (best < 0.6)
            return new Edge(band, band, 0, 0);
        var (before, behind) = (0, 0);
        while (before < band && Covered(from - before - 1, to - before - 1) > 0.5 * best)
            before++;
        while (behind < band && Covered(from + behind + 1, to + behind + 1) > 0.5 * best)
            behind++;
        return new Edge(from, to, before, behind);
    }

    /// <summary>The paper's colour in <paramref name="box"/>: the pixel of median brightness (print covers far less than half).</summary>
    private static SKColor Paper(SKBitmap page, SKRectI box)
    {
        box.Intersect(new SKRectI(0, 0, page.Width, page.Height));
        var step = Math.Max(1, Math.Min(box.Width, box.Height) / 60);
        var sample = new List<SKColor>();
        for (var y = box.Top; y < box.Bottom; y += step)
        {
            for (var x = box.Left; x < box.Right; x += step)
                sample.Add(page.GetPixel(x, y));
        }
        if (sample.Count == 0)
            return SKColors.White;
        sample.Sort((a, b) => Luma(a).CompareTo(Luma(b)));
        return sample[sample.Count / 2];
    }

    private static int Luma(SKColor c) => (299 * c.Red + 587 * c.Green + 114 * c.Blue) / 1000;

    private static void Save(SKBitmap bitmap, string path)
    {
        using var file = File.Create(path);
        bitmap.Encode(file, SKEncodedImageFormat.Png, 100);
    }

    /// <summary>
    /// Writes a page of <paramref name="width"/> × <paramref name="height"/> points that shows <paramref name="picture"/>
    /// with the invisible text of <paramref name="pageText"/> (the page without its tables) and, over each cell, the text
    /// of its page in <paramref name="cellTexts"/>.
    /// </summary>
    public void Compose(string picture, string pageText, string? cellTexts, double width, double height, string output)
    {
        using var document = new PdfDocument();
        var page = document.AddPage();
        page.Width = XUnit.FromPoint(width);
        page.Height = XUnit.FromPoint(height);
        using (var gfx = XGraphics.FromPdfPage(page))
        using (var image = XImage.FromFile(picture))
        using (var text = XPdfForm.FromFile(pageText))
        using (var cells = cellTexts is null ? null : XPdfForm.FromFile(cellTexts))
        {
            if (cells is not null && cells.PageCount != Places.Count)
                throw new InvalidDataException($"Tesseract read {cells.PageCount} of {Places.Count} table cells.");
            gfx.DrawImage(image, 0, 0, width, height);
            gfx.DrawImage(text, 0, 0, width, height);
            var (scaleX, scaleY) = (width / Width, height / Height);
            for (var i = 0; cells is not null && i < Places.Count; i++)
            {
                cells.PageNumber = i + 1;
                var place = Places[i];
                gfx.DrawImage(cells, place.Left * scaleX, place.Top * scaleY, place.Width * scaleX, place.Height * scaleY);
            }
        }
        document.Save(output);
    }
}
