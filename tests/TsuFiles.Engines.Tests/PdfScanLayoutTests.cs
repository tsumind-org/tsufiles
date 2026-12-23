// A scanned PDF with its text recognized → an editable Word document (PdfDocumentReader.ScanLayout): tables found
// from the scan's rules, seals as pictures, black print in the automatic colour, no text boxes on the scan, the
// blank back of a sheet left out, and lines Tesseract wrote at the scan's slight angle still read (TG6).

using System.Globalization;
using System.Text;
using SkiaSharp;
using TsuFiles.Engines.Hwp.Hwpx;
using TsuFiles.Engines.Pdf;

namespace TsuFiles.Engines.Tests;

public class PdfScanLayoutTests(EngineFixture fx) : IClassFixture<EngineFixture>
{
    /// <summary>Pixels per point of the fake scans.</summary>
    private const int Scale = 2;

    private static string SavePng(SKBitmap bitmap, string folder, string name)
    {
        var png = Path.Combine(folder, name);
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(png, data.ToArray());
        return png;
    }

    /// <summary>
    /// A form "scanned" at 144 dpi: a 2 × 3 table drawn in pixels, its rules a little off level like a turned sheet's,
    /// its cells' words as Tesseract writes them (invisible text, a "|" stuck to one), and a red seal below it.
    /// </summary>
    private string Form(string folder)
    {
        using var bitmap = new SKBitmap(595 * Scale, 842 * Scale);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(new SKColor(250, 249, 245));
            using var ink = new SKPaint { Color = new SKColor(35, 35, 35), StrokeWidth = 2, IsAntialias = false };
            // Rows at 100, 140 and 180 pt, columns at 60, 200, 340 and 480 pt (y down from the top), leaning 1 px per 300.
            foreach (var y in new[] { 100, 140, 180 })
                canvas.DrawLine(60 * Scale, y * Scale, 480 * Scale, y * Scale + 3, ink);
            foreach (var x in new[] { 60, 200, 340, 480 })
                canvas.DrawLine(x * Scale, 100 * Scale, x * Scale, 180 * Scale + 3, ink);
            // Print strokes where the words are, so they are measured and painted out.
            foreach (var (x, y) in new[] { (70, 125), (210, 125), (350, 125), (70, 165), (210, 165), (350, 165) })
            {
                for (var i = 0; i < 48; i += 3)
                    canvas.DrawRect((x + i) * Scale, (y - 8) * Scale, 2, 8 * Scale, ink);
            }
            using var seal = new SKPaint { Color = new SKColor(215, 35, 35), Style = SKPaintStyle.Stroke, StrokeWidth = 3, IsAntialias = true };
            canvas.DrawCircle(400 * Scale, 300 * Scale, 30 * Scale, seal);
            canvas.DrawCircle(400 * Scale, 300 * Scale, 22 * Scale, seal);
        }
        var png = SavePng(bitmap, folder, "form.png");

        var pdf = new PdfBuilder().NewPage();
        pdf.Picture(png, 0, 0, 595, 842);
        var font = pdf.Font();
        pdf.Invisible("STT", 12, font, 70, 125).Invisible("|Tieu", 12, font, 205, 125).Invisible("chi", 12, font, 240, 125)
            .Invisible("Can cu", 12, font, 350, 125).Invisible("1", 12, font, 70, 165).Invisible("Ket noi", 12, font, 210, 165)
            .Invisible("|", 12, font, 335, 165).Invisible("Khoan 6", 12, font, 350, 165).Invisible("Noi nhan", 12, font, 70, 260);
        return pdf.Save(Path.Combine(folder, "form.pdf"));
    }

    private static IEnumerable<HBlock> AllBlocks(IEnumerable<HBlock> blocks) =>
        blocks.SelectMany(b => b is HTable t ? new[] { b }.Concat(AllBlocks(t.Rows.SelectMany(r => r.Cells).SelectMany(c => c.Blocks))) : [b]);

    private static string Text(IEnumerable<HBlock> blocks) =>
        string.Join("\n", AllBlocks(blocks).OfType<HParagraph>().Select(p => string.Concat(p.Inlines.OfType<HText>().Select(t => t.Text))).Where(t => t.Length > 0));

    [Fact]
    public void A_scanned_form_becomes_a_word_table_with_its_seal_as_a_picture()
    {
        var path = Form(fx.NewFolder());

        var document = PdfDocumentReader.ReadWithOcrLayer(path, Path.Combine(fx.NewFolder(), "media"), layout: true);

        var blocks = Assert.Single(document.Sections).Blocks;
        var table = AllBlocks(blocks).OfType<HTable>().Single(t => t.Rows.Count == 2);
        Assert.Equal(3, table.ColumnCount);
        string Cell(int row, int column) => Text(table.Rows[row].Cells[column].Blocks);
        Assert.Equal("STT", Cell(0, 0));
        Assert.Equal("Tieu chi", Cell(0, 1)); // the bar Tesseract read off the rule is gone
        Assert.Equal("Can cu", Cell(0, 2));
        Assert.Equal("Ket noi", Cell(1, 1));
        Assert.Equal("Khoan 6", Cell(1, 2));
        Assert.Contains(table.Rows[0].Cells, c => c.Borders is { Left.Style: not HBorderStyle.None });
        Assert.Contains("Noi nhan", Text(blocks));

        // Text, not text boxes on the scan; black print keeps the automatic colour (white in Word's dark mode, on a dark page).
        var inlines = AllBlocks(blocks).OfType<HParagraph>().SelectMany(p => p.Inlines).ToList();
        Assert.Empty(inlines.OfType<HTextBox>());
        var runs = inlines.OfType<HText>().Where(t => t.Text.Trim().Length > 0).ToList();
        Assert.All(runs, r => Assert.Null(r.Format.Color));
        Assert.All(runs, r => Assert.Equal("Times New Roman", r.Format.Font));

        // The seal: one picture, not the whole page, its paper transparent.
        var seal = Assert.Single(inlines.OfType<HImage>());
        using var picture = SKBitmap.Decode(seal.Path);
        Assert.InRange(picture.Width, 60 * 1.5, 80 * 3);
        Assert.Equal(0, picture.GetPixel(picture.Width / 2, picture.Height / 2).Alpha);
    }

    [Fact]
    public async Task A_recognized_scan_is_editable_text_in_the_exact_layout_too()
    {
        var path = Form(fx.NewFolder());

        var document = await DocumentReaders.ReadAsync(path, "pdf", fx.NewFolder(), TestContext.Current.CancellationToken, ocrLayer: true, exactLayout: true);

        var blocks = document.Sections.SelectMany(s => s.Blocks).ToList();
        Assert.Contains(AllBlocks(blocks), b => b is HTable { Rows.Count: 2 });
        Assert.Empty(AllBlocks(blocks).OfType<HParagraph>().SelectMany(p => p.Inlines).OfType<HTextBox>());
    }

    [Fact]
    public void The_blank_back_of_a_sheet_is_left_out()
    {
        var folder = fx.NewFolder();
        var form = Form(folder);
        // The back of the sheet: light grey print showing through, nothing recognized.
        using var back = new SKBitmap(595 * Scale, 842 * Scale);
        using (var canvas = new SKCanvas(back))
        {
            canvas.Clear(new SKColor(250, 249, 245));
            using var through = new SKPaint { Color = new SKColor(225, 225, 222) };
            for (var y = 100; y < 700; y += 20)
                canvas.DrawRect(60 * Scale, y * Scale, 400 * Scale, 6 * Scale, through);
        }
        var png = SavePng(back, folder, "back.png");
        var pdf = new PdfBuilder().NewPage();
        pdf.Picture(Path.Combine(folder, "form.png"), 0, 0, 595, 842);
        pdf.Invisible("Noi nhan", 12, pdf.Font(), 70, 260);
        pdf.NewPage().Picture(png, 0, 0, 595, 842);
        var path = pdf.Save(Path.Combine(folder, "two.pdf"));
        Assert.True(File.Exists(form));

        var document = PdfDocumentReader.ReadWithOcrLayer(path, Path.Combine(fx.NewFolder(), "media"), layout: true);

        var blocks = document.Sections.SelectMany(s => s.Blocks).ToList();
        Assert.Contains("Noi nhan", Text(blocks));
        // Only the seal is a picture: no page-sized scan of the back.
        Assert.DoesNotContain(AllBlocks(blocks).OfType<HParagraph>().SelectMany(p => p.Inlines).OfType<HImage>(), i => i.Width > 30_000);
        Assert.Single(document.Sections);
    }

    /// <summary>
    /// Two scanned pages of running text from 100 pt (the second 3 pt further right, as sheets lie in a scanner); the
    /// first with a registry stamp beside the paper's edge: its words from 33 pt, its red ring from 40 pt.
    /// </summary>
    private static string Stamped(string folder)
    {
        using var bitmap = new SKBitmap(595 * Scale, 842 * Scale);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(new SKColor(250, 249, 245));
            using var seal = new SKPaint { Color = new SKColor(215, 35, 35), Style = SKPaintStyle.Stroke, StrokeWidth = 3, IsAntialias = true };
            canvas.DrawCircle(65 * Scale, 170 * Scale, 25 * Scale, seal);
            canvas.DrawCircle(65 * Scale, 170 * Scale, 18 * Scale, seal);
        }
        var stamped = SavePng(bitmap, folder, "stamped.png");
        bitmap.Erase(new SKColor(250, 249, 245));
        var plain = SavePng(bitmap, folder, "plain.png");

        var pdf = new PdfBuilder();
        foreach (var (png, x) in new[] { (stamped, 100), (plain, 103) })
        {
            pdf.NewPage().Picture(png, 0, 0, 595, 842);
            var font = pdf.Font();
            if (png == stamped)
                pdf.Invisible("CONG VAN DEN", 9, font, 33, 100);
            for (var paragraph = 0; paragraph < 3; paragraph++)
            {
                for (var line = 0; line < 4; line++)
                    pdf.Invisible("Nghi dinh nay quy dinh chi tiet viec thi hanh cac dieu", 13, font, line == 0 ? x + 28 : x, 260 + paragraph * 110 + line * 18);
            }
        }
        return pdf.Save(Path.Combine(folder, "stamped.pdf"));
    }

    [Fact]
    public void A_stamp_beside_the_text_does_not_widen_the_margin_of_a_scan()
    {
        var document = PdfDocumentReader.ReadWithOcrLayer(Stamped(fx.NewFolder()), Path.Combine(fx.NewFolder(), "media"), layout: true);

        var section = Assert.Single(document.Sections);
        Assert.InRange(section.Page!.Left, 9_800, 10_200); // the running text's, not the stamp's 33 pt
        var paragraphs = section.Blocks.OfType<HParagraph>().ToList();
        var body = paragraphs.Where(p => Text([p]).StartsWith("Nghi dinh", StringComparison.Ordinal)).ToList();
        Assert.Equal(6, body.Count);
        Assert.All(body, p => Assert.InRange(p.Format.Left ?? 0, -100, 400));
        Assert.All(body, p => Assert.InRange(p.Format.FirstLine ?? 0, 2_600, 3_000));
        // The stamp keeps its place on the paper: words and ring hang out into the margin.
        Assert.InRange(paragraphs.Single(p => Text([p]).Contains("CONG VAN DEN", StringComparison.Ordinal)).Format.Left ?? 0, -6_900, -6_500);
        Assert.InRange(paragraphs.Single(p => p.Inlines.OfType<HImage>().Any()).Format.Left ?? 0, -6_700, -5_500);
    }

    [Fact]
    public void A_speck_near_the_right_edge_moves_neither_the_margin_nor_the_middle_of_a_scan()
    {
        var folder = fx.NewFolder();
        using var bitmap = new SKBitmap(595 * Scale, 842 * Scale);
        bitmap.Erase(new SKColor(250, 249, 245));
        var paper = SavePng(bitmap, folder, "paper.png");
        const string line = "Nghi dinh nay quy dinh chi tiet viec thi hanh cac dieu khoan cua Luat Dat dai nam";
        var pdf = new PdfBuilder();
        pdf.NewPage().Picture(paper, 0, 0, 595, 842);
        var font = pdf.Font();
        var width = pdf.Width(line, 13, font);
        pdf.Invisible("QUYET DINH", 13, font, 100 + (width - pdf.Width("QUYET DINH", 13, font)) / 2, 150);
        for (var paragraph = 0; paragraph < 3; paragraph++)
        {
            for (var l = 0; l < 4; l++)
                pdf.Invisible(line, 13, font, 100, 260 + paragraph * 110 + l * 18);
        }
        pdf.Invisible("vet ban", 9, font, 550, 700);

        var document = PdfDocumentReader.ReadWithOcrLayer(pdf.Save(Path.Combine(folder, "speck.pdf")), Path.Combine(folder, "media"), layout: true);

        var section = Assert.Single(document.Sections);
        var right = (595 - 100 - width) * 100;
        Assert.InRange(section.Page!.Right, right - 200, right + 200); // the running text's, not the speck's
        var paragraphs = section.Blocks.OfType<HParagraph>().ToList();
        Assert.Equal(HAlign.Center, paragraphs.Single(p => Text([p]).Contains("QUYET DINH", StringComparison.Ordinal)).Format.Align);
        // The speck keeps its line: it hangs out into the margin.
        Assert.True(paragraphs.Single(p => Text([p]).Contains("vet ban", StringComparison.Ordinal)).Format.Right < 0);
    }

    /// <summary>
    /// A PDF whose invisible line of text is drawn at <paramref name="degrees"/>, as Tesseract writes the lines of a
    /// slightly turned scan (written by hand: the test builder draws level text only).
    /// </summary>
    private static string Tilted(string folder, double degrees, string text)
    {
        var a = degrees * Math.PI / 180;
        string F(double v) => v.ToString("0.#####", CultureInfo.InvariantCulture);
        var content = $"BT 3 Tr /F1 12 Tf {F(Math.Cos(a))} {F(Math.Sin(a))} {F(-Math.Sin(a))} {F(Math.Cos(a))} 72 700 Tm ({text}) Tj ET";
        var objects = new[]
        {
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Contents 4 0 R /Resources << /Font << /F1 5 0 R >> >> >>",
            $"<< /Length {content.Length} >>\nstream\n{content}\nendstream",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
        };
        var pdf = new StringBuilder("%PDF-1.4\n");
        var offsets = new List<int>();
        for (var i = 0; i < objects.Length; i++)
        {
            offsets.Add(pdf.Length);
            pdf.Append(CultureInfo.InvariantCulture, $"{i + 1} 0 obj\n{objects[i]}\nendobj\n");
        }
        var xref = pdf.Length;
        pdf.Append(CultureInfo.InvariantCulture, $"xref\n0 {objects.Length + 1}\n0000000000 65535 f \n");
        foreach (var offset in offsets)
            pdf.Append(CultureInfo.InvariantCulture, $"{offset:D10} 00000 n \n");
        pdf.Append(CultureInfo.InvariantCulture, $"trailer\n<< /Size {objects.Length + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        var path = Path.Combine(folder, $"tilt-{degrees.ToString(CultureInfo.InvariantCulture)}.pdf");
        File.WriteAllText(path, pdf.ToString(), Encoding.ASCII);
        return path;
    }

    [Theory]
    [InlineData(0.34, true)] // "2324_UBND-VP": two thirds of page 1 were lost
    [InlineData(-1.5, true)]
    [InlineData(20, false)] // turned text stays out of the flow, as before
    public void Lines_at_a_scans_slight_angle_are_read(double degrees, bool read)
    {
        var path = Tilted(fx.NewFolder(), degrees, "Can cu Cong van so 8508");

        var text = Text(PdfDocumentReader.ReadWithOcrLayer(path, Path.Combine(fx.NewFolder(), "media")).Sections.SelectMany(s => s.Blocks));

        Assert.Equal(read, text.Contains("Can cu Cong van so 8508", StringComparison.Ordinal));
    }
}
