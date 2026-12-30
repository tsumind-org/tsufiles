// The tables of a scan read cell by cell (TableCellPictures), and print that is no rule (TG6).

using System.Diagnostics;
using SkiaSharp;
using TsuFiles.Core.Conversion;
using TsuFiles.Core.Presets;
using TsuFiles.Engines.Hwp.Hwpx;
using TsuFiles.Engines.Ocr;
using TsuFiles.Engines.Pdf;

namespace TsuFiles.Engines.Tests;

public class ScanTableOcrTests(EngineFixture fx) : IClassFixture<EngineFixture>
{
    private const int Dpi = 300;

    private static int Px(double points) => (int)Math.Round(points * Dpi / 72);

    private static readonly int[] ColumnEdges = [60, 150, 240, 330];

    private static readonly int[] RowEdges = [100, 160, 220];

    /// <summary>
    /// A page scanned at 300 dpi with a 2 × 3 table, its rules a little off level; <paramref name="cell"/> draws a cell's
    /// print (row, column, the cell's box in pixels). The last cell is left empty.
    /// </summary>
    private static string TablePage(string folder, Action<SKCanvas, int, int, SKRect> cell)
    {
        using var bitmap = new SKBitmap(Px(400), Px(560));
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(new SKColor(250, 249, 245));
            using var ink = new SKPaint { Color = new SKColor(35, 35, 35), StrokeWidth = 4, IsAntialias = false };
            foreach (var y in RowEdges)
                canvas.DrawLine(Px(60), Px(y), Px(330), Px(y) + 8, ink);
            foreach (var x in ColumnEdges)
                canvas.DrawLine(Px(x), Px(100), Px(x), Px(220) + 8, ink);
            for (var r = 0; r < 2; r++)
            {
                for (var c = 0; c < 3; c++)
                {
                    if (r * 3 + c < 5)
                        cell(canvas, r, c, new SKRect(Px(ColumnEdges[c]), Px(RowEdges[r]), Px(ColumnEdges[c + 1]), Px(RowEdges[r + 1])));
                }
            }
        }
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        var path = Path.Combine(folder, "table.png");
        File.WriteAllBytes(path, data.ToArray());
        return path;
    }

    private static void Bars(SKCanvas canvas, int row, int column, SKRect box)
    {
        using var ink = new SKPaint { Color = new SKColor(35, 35, 35), IsAntialias = false };
        for (var i = 0; i < 12; i++)
            canvas.DrawRect(box.Left + 40 + i * 14, box.Top + 90, 5, 34, ink);
    }

    [Fact]
    public void Each_cell_with_print_becomes_a_picture_without_its_rules()
    {
        var folder = fx.NewFolder();
        TablePage(folder, Bars);

        var cells = TableCellPictures.Write(folder, "table.png", "p0", Dpi);

        Assert.NotNull(cells);
        var names = File.ReadAllLines(Path.Combine(folder, cells.List!));
        Assert.Equal(5, names.Length); // the empty cell is not read
        Assert.Equal(5, cells.Places.Count);
        Assert.InRange(cells.Places[1].MidX, Px(195) - 6, Px(195) + 6); // row by row, left to right
        foreach (var name in names)
        {
            using var picture = SKBitmap.Decode(Path.Combine(folder, name));
            var dark = picture.Pixels.Count(c => c.Red < 128);
            Assert.Equal(12 * 5 * 34, dark); // the print as it was, nothing of the rules
        }
        // The page read as a whole has no table any more (a corner where rules cross may leave a speck).
        using var page = SKBitmap.Decode(Path.Combine(folder, cells.Page));
        Assert.InRange(page.Pixels.Count(c => c.Red < 128), 0, 60);
    }

    /// <summary>A page at 300 dpi with a 3 × 4 table, its rules <paramref name="stroke"/> pixels wide.</summary>
    private static SKBitmap Grid(int stroke, SKColor ink)
    {
        var bitmap = new SKBitmap(Px(400), Px(560));
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.White);
        using var paint = new SKPaint { Color = ink, IsAntialias = false };
        foreach (var y in new[] { 200, 240, 280, 320 })
            canvas.DrawRect(Px(60), Px(y), Px(280), stroke, paint);
        foreach (var x in new[] { 60, 120, 201, 260, 340 })
            canvas.DrawRect(Px(x), Px(200), stroke, Px(120), paint);
        return bitmap;
    }

    [Fact]
    public void Rules_one_pixel_wide_make_a_table()
    {
        // A screenshot of a table: grey at the size rules are looked for.
        using var picture = Grid(1, new SKColor(46, 46, 46));

        var cells = Assert.Single(PdfDocumentReader.ScanCells(picture, Dpi));
        Assert.True(cells.Count == 12, string.Join(" ", cells));
    }

    [Fact]
    public void A_streak_down_the_sheet_is_no_column()
    {
        using var picture = Grid(4, new SKColor(35, 35, 35));
        using (var canvas = new SKCanvas(picture))
        {
            using var dirt = new SKPaint { Color = new SKColor(90, 90, 90), IsAntialias = false };
            canvas.DrawRect(Px(160), 0, 3, picture.Height, dirt);
        }

        Assert.Equal(12, Assert.Single(PdfDocumentReader.ScanCells(picture, Dpi)).Count);
    }

    [Fact]
    public void A_page_without_a_ruled_table_is_read_as_it_is()
    {
        var folder = fx.NewFolder();
        using var bitmap = new SKBitmap(Px(400), Px(560));
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.White);
            Bars(canvas, 0, 0, new SKRect(Px(60), Px(100), Px(150), Px(160)));
        }
        using (var file = File.Create(Path.Combine(folder, "page.png")))
            bitmap.Encode(file, SKEncodedImageFormat.Png, 100);

        Assert.Null(TableCellPictures.Write(folder, "page.png", "p0", Dpi));
        Assert.Equal(["page.png"], Directory.GetFiles(folder).Select(Path.GetFileName));
    }

    [Fact]
    public void A_stamp_standing_alone_is_read_apart_from_the_title_beside_it()
    {
        var folder = fx.NewFolder();
        using var bitmap = new SKBitmap(Px(400), Px(560));
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.White);
            using var ink = new SKPaint { Color = new SKColor(35, 35, 35), Style = SKPaintStyle.Stroke, StrokeWidth = 4, IsAntialias = false };
            canvas.DrawRect(Px(40), Px(100), Px(110), Px(50), ink);
            Bars(canvas, 0, 0, new SKRect(Px(40), Px(100), Px(150), Px(150)));
        }
        using (var file = File.Create(Path.Combine(folder, "page.png")))
            bitmap.Encode(file, SKEncodedImageFormat.Png, 100);

        var cells = TableCellPictures.Write(folder, "page.png", "p0", Dpi);

        var place = Assert.Single(cells!.Places);
        Assert.InRange(place.MidX, Px(95) - 6, Px(95) + 6);
        using var page = SKBitmap.Decode(Path.Combine(folder, cells.Page));
        Assert.InRange(page.Pixels.Count(c => c.Red < 128), 0, 60);
    }

    /// <summary>
    /// Pages are read side by side: a program started for one page while the picture of another is open must not keep
    /// that picture from being deleted (it failed the whole scan).
    /// </summary>
    [Fact]
    public async Task A_page_can_be_deleted_while_programs_started_during_its_reading_run()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Inherited file handles lock a file on Windows only.");
        var folder = fx.NewFolder();
        var picture = Path.Combine(folder, "page.png");
        // Paper with grain: slow to decode, without print.
        using (var bitmap = new SKBitmap(1600, 2200))
        {
            var random = new Random(1);
            bitmap.Pixels = Enumerable.Range(0, bitmap.Width * bitmap.Height).Select(_ => new SKColor(255, 255, (byte)random.Next(245, 256))).ToArray();
            using var file = File.Create(picture);
            bitmap.Encode(file, SKEncodedImageFormat.Png, 100);
        }

        var children = new List<Process>();
        try
        {
            var reading = Task.Run(() => TableCellPictures.Write(folder, "page.png", "p0", Dpi), TestContext.Current.CancellationToken);
            while (!reading.IsCompleted && children.Count < 20)
            {
                children.Add(Process.Start(new ProcessStartInfo("ping", "-n 30 127.0.0.1")
                {
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    CreateNoWindow = true,
                })!);
            }
            await reading;
            Assert.NotEmpty(children);

            File.Delete(picture);
            Assert.False(File.Exists(picture));
        }
        finally
        {
            foreach (var child in children)
            {
                child.Kill();
                child.Dispose();
            }
        }
    }

    /// <summary>Looking for frames takes a time that grows with the cube of the rules: a page full of dashes has none.</summary>
    [Theory]
    [InlineData(10, true)]
    [InlineData(300, false)]
    public void A_page_full_of_dashes_is_not_searched_for_frames(int rows, bool found)
    {
        using var page = new SKBitmap(1190, 1684);
        using (var canvas = new SKCanvas(page))
        using (var ink = new SKPaint { Color = SKColors.Black, Style = SKPaintStyle.Stroke, StrokeWidth = 2 })
        {
            canvas.Clear(SKColors.White);
            canvas.DrawRect(100, 60, 280, 120, ink);
            for (var row = 0; row < rows; row++)
            {
                for (var x = 40 + row % 2 * 30; x < 1100; x += 60)
                    canvas.DrawLine(x, 260 + row * 4, x + 44, 260 + row * 4, ink);
            }
        }

        Assert.Equal(found ? 1 : 0, PdfDocumentReader.ScanCells(page, 144).Count);
    }

    [Fact]
    public void The_text_of_every_cell_lies_over_its_cell()
    {
        var folder = fx.NewFolder();
        var picture = TablePage(folder, Bars);
        var cells = TableCellPictures.Write(folder, "table.png", "p0", Dpi)!;
        // What Tesseract writes: the page's own text, and a page per cell as large as its picture.
        var page = new PdfBuilder().NewPage(400, 560);
        page.Invisible("Heading", 12, page.Font(), 60, 500).Save(Path.Combine(folder, "text.pdf"));
        var texts = new PdfBuilder();
        for (var i = 0; i < cells.Places.Count; i++)
        {
            texts.NewPage(cells.Places[i].Width * 72.0 / Dpi, cells.Places[i].Height * 72.0 / Dpi);
            texts.Invisible($"cell{i}", 10, texts.Font(), 20, 30);
        }
        texts.Save(Path.Combine(folder, "cells.pdf"));
        var output = Path.Combine(folder, "out.pdf");

        cells.Compose(picture, Path.Combine(folder, "text.pdf"), Path.Combine(folder, "cells.pdf"), 400, 560, output);

        var document = PdfDocumentReader.ReadWithOcrLayer(output, Path.Combine(fx.NewFolder(), "media"), layout: true);
        var blocks = document.Sections.SelectMany(s => s.Blocks).ToList();
        var table = Assert.Single(blocks.OfType<HTable>());
        Assert.Equal([["cell0", "cell1", "cell2"], ["cell3", "cell4", ""]],
            table.Rows.Select(r => r.Cells.Select(c => Text(c.Blocks)).ToArray()).ToArray());
        Assert.Contains("Heading", Text(blocks));
    }

    private static string Text(IEnumerable<HBlock> blocks) =>
        string.Join(" ", blocks.OfType<HParagraph>().Select(p => string.Concat(p.Inlines.OfType<HText>().Select(t => t.Text)))).Trim();

    [Fact]
    public async Task Tesseract_reads_neighbouring_cells_apart()
    {
        Assert.SkipUnless(TesseractConverter.Locate() is not null, "Tesseract is not installed (pwsh build/fetch-engines.ps1 -Only 7zip,tesseract)");
        var folder = fx.NewFolder();
        string[][] print = [["system", "must be", "Clause"], ["connects", "reported", "unused"]];
        string[][] second = [["that", "seven", "eleven"], ["the page", "by law", "unused"]];
        var png = TablePage(folder, (canvas, row, column, box) =>
        {
            // Print that nearly fills its column, two lines close together: read across, the rows run into one another.
            using var ink = new SKPaint { Color = new SKColor(35, 35, 35), IsAntialias = true };
            using var font = new SKFont(SKTypeface.FromFamilyName("Arial"), Px(16));
            canvas.DrawText(print[row][column], box.Left + 16, box.Top + Px(22 + 4 * column), font, ink);
            canvas.DrawText(second[row][column], box.Left + 16, box.Top + Px(42 + 4 * column), font, ink);
        });
        var scan = (await fx.ConvertAsync([png], new Preset { TargetFormat = "pdf" })).Outputs.Single();

        var job = await fx.ConvertAsync([scan], new Preset { TargetFormat = "pdf", Pdf = { Ocr = true, OcrLanguage = "eng" } });

        Assert.True(job.State == JobState.Completed, string.Join("; ", job.Files.Select(f => $"{f.ErrorKey} {f.ErrorDetail}")));
        var document = PdfDocumentReader.ReadWithOcrLayer(job.Outputs.Single(), Path.Combine(fx.NewFolder(), "media"), layout: true);
        var table = Assert.Single(document.Sections.SelectMany(s => s.Blocks).OfType<HTable>());
        Assert.Equal([["system that", "must be seven", "Clause eleven"], ["connects the page", "reported by law", ""]],
            table.Rows.Select(r => r.Cells.Select(c => Text(c.Blocks)).ToArray()).ToArray());
    }

    /// <summary>
    /// A line of scanned print whose letters' feet run into each other is no rule; the short rule centred under a title
    /// is one, and becomes the bottom border of a paragraph.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Only_a_rule_standing_alone_is_a_paragraphs_rule(bool ruled)
    {
        const int scale = 2;
        var folder = fx.NewFolder();
        using var bitmap = new SKBitmap(595 * scale, 842 * scale);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.White);
            using var ink = new SKPaint { Color = new SKColor(30, 30, 30), IsAntialias = false };
            // Stems 8 pt high, from 200 to 400 pt, baseline 120 pt from the top; their serifs joined over the middle.
            for (var x = 200; x < 400; x += 5)
                canvas.DrawRect(x * scale, 112 * scale, 2, 8 * scale, ink);
            canvas.DrawRect(250 * scale, 120 * scale - 2, 100 * scale, 2, ink);
            if (ruled)
                canvas.DrawRect(260 * scale, 126 * scale, 80 * scale, 2, ink);
        }
        var png = Path.Combine(folder, "page.png");
        using (var file = File.Create(png))
            bitmap.Encode(file, SKEncodedImageFormat.Png, 100);
        var pdf = new PdfBuilder().NewPage();
        pdf.Picture(png, 0, 0, 595, 842);
        var font = pdf.Font();
        const string title = "Regulations on personal data";
        pdf.Invisible(title, 12 * 200 / pdf.Width(title, 12, font), font, 200, 120);
        var path = pdf.Save(Path.Combine(folder, "page.pdf"));

        var document = PdfDocumentReader.ReadWithOcrLayer(path, Path.Combine(folder, "media"), layout: true);

        var paragraphs = document.Sections.SelectMany(s => s.Blocks).OfType<HParagraph>().ToList();
        Assert.Contains(title, Text(paragraphs));
        Assert.Equal(ruled ? 1 : 0, paragraphs.Count(p => p.Format.Borders is { Bottom.Style: not HBorderStyle.None }));
    }
}
