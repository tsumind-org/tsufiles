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
    public void Only_the_drawn_tables_of_a_scan_become_sheets()
    {
        var form = PdfTablesConverter.Build(PdfDocumentReader.ReadWithOcrLayer(Form(fx.NewFolder()), Path.Combine(fx.NewFolder(), "media"), layout: true));
        Assert.Single(form.Sheets);

        // An official letter without a table: its letterhead, two blocks side by side, is no sheet.
        var folder = fx.NewFolder();
        using var bitmap = new SKBitmap(595 * Scale, 842 * Scale);
        bitmap.Erase(SKColors.White);
        var pdf = new PdfBuilder().NewPage();
        pdf.Picture(SavePng(bitmap, folder, "letter.png"), 0, 0, 595, 842);
        var font = pdf.Font();
        pdf.Invisible("UBND XA NUI CAM", 12, font, 60, 60).Invisible("CONG HOA XA HOI CHU NGHIA VIET NAM", 12, font, 300, 60)
            .Invisible("So: 12/UBND", 12, font, 60, 76).Invisible("Doc lap - Tu do - Hanh phuc", 12, font, 320, 76)
            .Invisible("Kinh gui cac phong ban chuyen mon", 12, font, 60, 140);
        var letter = PdfDocumentReader.ReadWithOcrLayer(pdf.Save(Path.Combine(folder, "letter.pdf")), Path.Combine(folder, "media"), layout: true);
        Assert.Contains(AllBlocks(letter.Sections.SelectMany(s => s.Blocks)), b => b is HTable { Layout: true });
        Assert.Empty(PdfTablesConverter.Build(letter).Sheets);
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

    private const string BodyLine = "Nghi dinh nay quy dinh chi tiet viec thi hanh cac dieu khoan cua Luat Dat dai nam";

    /// <summary>A sheet at 200 dpi with a red ring of 100 pt, or a red bar as wide as a heading, and black lines across it.</summary>
    private static SKBitmap Sealed(bool ring, bool print)
    {
        const float scale = 200f / 72;
        var bitmap = new SKBitmap((int)(595 * scale), (int)(842 * scale), SKColorType.Rgba8888, SKAlphaType.Opaque);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.White);
        canvas.Scale(scale);
        using var black = new SKPaint { Color = SKColors.Black };
        using var red = new SKPaint { Color = new SKColor(215, 35, 35), Style = SKPaintStyle.Stroke, StrokeWidth = 3 };
        if (print)
        {
            for (var y = 160; y < 240; y += 18)
                canvas.DrawRect(100, y, 400, 5, black);
        }
        if (ring)
        {
            canvas.DrawCircle(300, 200, 50, red);
            canvas.DrawCircle(300, 200, 35, red);
        }
        else
        {
            canvas.DrawRect(100, 180, 400, 40, red);
        }
        return bitmap;
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)] // nothing to read under it
    [InlineData(false, true, false)] // a red frame or heading as wide as the text is no seal
    public void A_seal_over_print_is_taken_off_what_tesseract_reads(bool ring, bool print, bool removed)
    {
        using var bitmap = Sealed(ring, print);
        static int Count(SKBitmap b, Func<SKColor, bool> what) => b.Pixels.Count(what);
        static bool Red(SKColor c) => c.Red - Math.Max(c.Green, c.Blue) > 50;
        static bool Black(SKColor c) => c.Red < 60 && c.Green < 60;
        var (red, black) = (Count(bitmap, Red), Count(bitmap, Black));
        Assert.True(red > 0);

        Assert.Equal(removed, PdfDocumentReader.RemoveSeals(bitmap, 200));

        Assert.Equal(removed ? 0 : red, Count(bitmap, Red));
        Assert.True(Count(bitmap, Black) >= black); // no print is lost
    }

    [Fact]
    public void A_seal_across_text_floats_over_it_and_takes_no_room()
    {
        var folder = fx.NewFolder();
        using var bitmap = new SKBitmap(595 * Scale, 842 * Scale);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(new SKColor(250, 249, 245));
            using var red = new SKPaint { Color = new SKColor(215, 35, 35), Style = SKPaintStyle.Stroke, StrokeWidth = 3, IsAntialias = true };
            canvas.DrawCircle(520 * Scale, 300 * Scale, 40 * Scale, red);
            canvas.DrawCircle(520 * Scale, 300 * Scale, 30 * Scale, red);
        }
        var pdf = new PdfBuilder();
        pdf.NewPage().Picture(SavePng(bitmap, folder, "seal.png"), 0, 0, 595, 842);
        var font = pdf.Font();
        for (var l = 0; l < 12; l++)
            pdf.Invisible(BodyLine, 13, font, 100, 200 + l * 18);

        var document = PdfDocumentReader.ReadWithOcrLayer(pdf.Save(Path.Combine(folder, "seal.pdf")), Path.Combine(folder, "media"), layout: true);

        var blocks = Assert.Single(document.Sections).Blocks;
        var holder = Assert.Single(blocks.OfType<HParagraph>(), p => p.Inlines.OfType<HImage>().Any());
        Assert.NotNull(Assert.Single(holder.Inlines.OfType<HImage>()).Anchor);
        Assert.Contains("Nghi dinh", Text([holder])); // held by text, not by a paragraph of its own
    }

    [Fact]
    public void A_signature_line_at_the_papers_edge_does_not_move_the_other_pages_up()
    {
        var folder = fx.NewFolder();
        using var bitmap = new SKBitmap(595 * Scale, 842 * Scale);
        bitmap.Erase(new SKColor(250, 249, 245));
        var paper = SavePng(bitmap, folder, "paper.png");
        var pdf = new PdfBuilder();
        foreach (var start in new[] { 100, 80, 84, 200 })
        {
            pdf.NewPage().Picture(paper, 0, 0, 595, 842);
            var font = pdf.Font();
            if (start == 100)
                pdf.Invisible("Ky boi Cong Thong tin", 7, font, 400, 12);
            for (var l = 0; l < 20; l++)
                pdf.Invisible(BodyLine, 13, font, 100, start + l * 18);
        }

        var document = PdfDocumentReader.ReadWithOcrLayer(pdf.Save(Path.Combine(folder, "tops.pdf")), Path.Combine(folder, "media"), layout: true);

        Assert.Equal(2, document.Sections.Count);
        Assert.Equal(1_800, document.Sections[0].Page!.Top);
        Assert.InRange(document.Sections[1].Page!.Top, 6_300, 7_400);
        var starts = document.Sections[1].Blocks.OfType<HParagraph>().Where(p => p.Inlines.Count > 0).ToList();
        Assert.Equal(0, starts[0].Format.Before ?? 0);
        Assert.InRange(document.Sections[1].Blocks.OfType<HParagraph>().Last(p => p.PageBreakBefore).Format.Before ?? 0, 11_000, 13_000); // the page that starts lower
    }

    /// <summary>Only the table grows in Word: the small one of a page's heading leaves the page where it is.</summary>
    [Theory]
    [InlineData(20, true)]
    [InlineData(2, false)]
    public void A_full_scanned_page_starts_higher_by_what_its_table_grows(int rows, bool higher)
    {
        var folder = fx.NewFolder();
        using var bitmap = new SKBitmap(595 * Scale, 842 * Scale);
        bitmap.Erase(new SKColor(250, 249, 245));
        var plain = SavePng(bitmap, folder, "plain.png");
        using (var canvas = new SKCanvas(bitmap))
        {
            using var black = new SKPaint { Color = SKColors.Black };
            for (var row = 0; row <= rows; row++)
                canvas.DrawRect(100 * Scale, (70 + 30 * row) * Scale, 400 * Scale, Scale, black);
            foreach (var x in new[] { 100, 300, 500 })
                canvas.DrawRect(x * Scale, 70 * Scale, Scale, (30 * rows + 1) * Scale, black);
        }
        var ruled = SavePng(bitmap, folder, "ruled.png");
        var pdf = new PdfBuilder();
        foreach (var table in new[] { false, false, true })
        {
            pdf.NewPage().Picture(table ? ruled : plain, 0, 0, 595, 842);
            var font = pdf.Font();
            for (var row = 0; table && row < rows; row++)
            {
                pdf.Invisible("Tieu chi", 13, font, 110, 90 + 30 * row);
                pdf.Invisible("Can cu", 13, font, 310, 90 + 30 * row);
            }
            for (var y = table ? 100 + 30 * rows : 82; y < 780; y += 18)
                pdf.Invisible(BodyLine, 13, font, 100, y);
        }

        var document = PdfDocumentReader.ReadWithOcrLayer(pdf.Save(Path.Combine(folder, "full.pdf")), Path.Combine(folder, "media"), layout: true);

        Assert.Contains(document.Sections[^1].Blocks, b => b is HTable t && t.Rows.Count == rows);
        Assert.InRange(document.Sections[0].Page!.Top, 6_000, 7_500);
        if (higher)
            Assert.InRange(document.Sections[^1].Page!.Top, 1_800, 4_000);
        else
            Assert.InRange(document.Sections[^1].Page!.Top, 6_000, 7_500);
    }

    [Fact]
    public void Frames_around_words_in_a_cell_do_not_hide_the_table()
    {
        var folder = fx.NewFolder();
        using var bitmap = new SKBitmap(595 * Scale, 842 * Scale);
        bitmap.Erase(new SKColor(250, 249, 245));
        using (var canvas = new SKCanvas(bitmap))
        {
            using var black = new SKPaint { Color = SKColors.Black, Style = SKPaintStyle.Stroke, StrokeWidth = Scale };
            foreach (var y in new[] { 100, 140, 180 })
                canvas.DrawLine(60 * Scale, y * Scale, 500 * Scale, y * Scale, black);
            foreach (var x in new[] { 60, 200, 500 })
                canvas.DrawLine(x * Scale, 100 * Scale, x * Scale, 180 * Scale, black);
            // "HỎA TỐC" and "KHẨN" in boxes of their own, clear of the cell's rules.
            canvas.DrawRect(220 * Scale, 148 * Scale, 90 * Scale, 22 * Scale, black);
            canvas.DrawRect(340 * Scale, 148 * Scale, 90 * Scale, 22 * Scale, black);
        }
        var pdf = new PdfBuilder();
        pdf.NewPage().Picture(SavePng(bitmap, folder, "frames.png"), 0, 0, 595, 842);
        var font = pdf.Font();
        pdf.Invisible("Kieu", 12, font, 70, 125).Invisible("Vi du", 12, font, 210, 125).Invisible("Dau", 12, font, 70, 165)
            .Invisible("HOA TOC", 12, font, 230, 163).Invisible("KHAN", 12, font, 350, 163);

        var document = PdfDocumentReader.ReadWithOcrLayer(pdf.Save(Path.Combine(folder, "frames.pdf")), Path.Combine(folder, "media"), layout: true);

        var table = Assert.Single(AllBlocks(Assert.Single(document.Sections).Blocks).OfType<HTable>());
        Assert.Equal((2, 2), (table.Rows.Count, table.ColumnCount));
        var text = Text(table.Rows[1].Cells[1].Blocks);
        Assert.Contains("HOA TOC", text);
        Assert.Contains("KHAN", text);
    }

    [Fact]
    public void Accents_read_as_a_line_of_their_own_are_dropped()
    {
        var folder = fx.NewFolder();
        using var bitmap = new SKBitmap(595 * Scale, 842 * Scale);
        bitmap.Erase(new SKColor(250, 249, 245));
        using (var canvas = new SKCanvas(bitmap))
        {
            using var black = new SKPaint { Color = SKColors.Black };
            canvas.DrawRect(150 * Scale, 188 * Scale, 30 * Scale, 4 * Scale, black); // ink under the misread word
        }
        var pdf = new PdfBuilder();
        pdf.NewPage().Picture(SavePng(bitmap, folder, "accents.png"), 0, 0, 595, 842);
        var font = pdf.Font();
        for (var l = 0; l < 8; l++)
            pdf.Invisible(BodyLine, 14, font, 60, 200 + l * 20);
        pdf.Invisible("AMZQ", 5, font, 150, 192);

        var document = PdfDocumentReader.ReadWithOcrLayer(pdf.Save(Path.Combine(folder, "accents.pdf")), Path.Combine(folder, "media"), layout: true);

        var text = Text(Assert.Single(document.Sections).Blocks);
        Assert.DoesNotContain("AMZQ", text);
        Assert.Contains("Nghi dinh nay", text);
    }

    [Theory]
    [InlineData("INTERNATIONAL", 80, 193, false)] // over the letters of the word: their accents, read once more
    [InlineData("INTERNATIONAL", 250, 193, true)] // beside it: a word of its own
    [InlineData("INTERNATIONAL", 80, 182, true)] // a line of small print above it
    [InlineData("((((((((((((((((((((", 80, 193, true)] // filled in over a row without letters, as high as a word
    public void A_short_word_a_bit_over_half_as_high_is_an_accent_only_within_a_longer_word(string line, int x, int baseline, bool kept)
    {
        var folder = fx.NewFolder();
        using var bitmap = new SKBitmap(595 * Scale, 842 * Scale);
        bitmap.Erase(new SKColor(250, 249, 245));
        using (var canvas = new SKCanvas(bitmap))
        {
            using var black = new SKPaint { Color = SKColors.Black };
            canvas.DrawRect(x * Scale, (baseline - 5) * Scale, 8 * Scale, 4 * Scale, black); // ink under the short word
        }
        var pdf = new PdfBuilder();
        pdf.NewPage().Picture(SavePng(bitmap, folder, "marks.png"), 0, 0, 595, 842);
        var font = pdf.Font();
        for (var l = 0; l < 8; l++)
            pdf.Invisible(line, 14, font, 60, 200 + l * 20);
        pdf.Invisible("zz", 8, font, x, baseline); // no narrow letters: measured in Times it must stay over 0.55 of the line

        var document = PdfDocumentReader.ReadWithOcrLayer(pdf.Save(Path.Combine(folder, "marks.pdf")), Path.Combine(folder, "media"), layout: true);

        var text = Text(Assert.Single(document.Sections).Blocks);
        Assert.Equal(kept, text.Contains("zz", StringComparison.Ordinal));
        Assert.Contains(line, text);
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

    /// <summary>A page "scanned" at 144 dpi with what <paramref name="draw"/> draws (points, y down) and the invisible words given (x, baseline from the top).</summary>
    private static string Drawn(string folder, Action<SKCanvas, SKPaint> draw, params (string Text, double X, double Y)[] words)
    {
        using var bitmap = new SKBitmap(595 * Scale, 842 * Scale);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(new SKColor(250, 249, 245));
            canvas.Scale(Scale);
            using var ink = new SKPaint { Color = new SKColor(35, 35, 35), Style = SKPaintStyle.Stroke, StrokeWidth = 1, IsAntialias = false };
            draw(canvas, ink);
            using var print = new SKPaint { Color = new SKColor(35, 35, 35) };
            foreach (var (text, x, y) in words)
            {
                for (var i = 0; i < 5 * text.Length; i += 3)
                    canvas.DrawRect((float)x + i, (float)y - 8, 1, 8, print);
            }
        }
        var pdf = new PdfBuilder().NewPage();
        pdf.Picture(SavePng(bitmap, folder, "drawn.png"), 0, 0, 595, 842);
        var font = pdf.Font();
        foreach (var (text, x, y) in words)
            pdf.Invisible(text, 12, font, x, y);
        return pdf.Save(Path.Combine(folder, "drawn.pdf"));
    }

    private (string Text, List<SKBitmap> Pictures, int Tables) ReadDrawn(string path)
    {
        var document = PdfDocumentReader.ReadWithOcrLayer(path, Path.Combine(fx.NewFolder(), "media"), layout: true);
        var blocks = document.Sections.SelectMany(s => s.Blocks).ToList();
        var pictures = AllBlocks(blocks).OfType<HParagraph>().SelectMany(p => p.Inlines).OfType<HImage>().Select(i => SKBitmap.Decode(File.ReadAllBytes(i.Path))).ToList();
        return (Text(blocks), pictures, AllBlocks(blocks).OfType<HTable>().Count(t => t.Rows.Count > 1));
    }

    [Theory]
    [InlineData("Ngay 09", true)]
    [InlineData("Ghi chu", false)] // a framed note keeps its text
    public void An_arrival_stamp_beside_the_title_is_a_picture(string word, bool stamp)
    {
        var path = Drawn(fx.NewFolder(), (canvas, ink) => canvas.DrawRect(60, 150, 110, 50, ink),
            (word, 75, 180), ("NGHI DINH", 280, 175), ("Can cu Luat To chuc Chinh phu", 120, 260));

        var (text, pictures, _) = ReadDrawn(path);

        Assert.Contains("NGHI DINH", text);
        Assert.Equal(!stamp, text.Contains(word, StringComparison.Ordinal));
        if (stamp)
            Assert.InRange(Assert.Single(pictures).Width, 110 * 1.5, 120 * 3);
        else
            Assert.Empty(pictures);
    }

    [Fact]
    public void A_diagram_of_free_frames_is_one_picture()
    {
        var path = Drawn(fx.NewFolder(), (canvas, ink) =>
            {
                canvas.DrawRect(90, 200, 400, 400, ink);
                for (var i = 0; i < 3; i++)
                {
                    canvas.DrawRect(120, 230 + i * 80, 130, 30, ink);
                    canvas.DrawRect(300, 230 + i * 80, 130, 30, ink);
                }
            }, ("So do bo tri", 100, 120), ("5b", 180, 250), ("5a", 360, 250));

        var (text, pictures, tables) = ReadDrawn(path);

        Assert.Equal("So do bo tri", text.Trim());
        Assert.Equal(0, tables);
        var picture = Assert.Single(pictures);
        Assert.InRange(picture.Height, 400 * 1.5, 420 * 3);
        // Black ink on white paper, not on nothing: it must show on a dark page too.
        Assert.Equal(255, picture.GetPixel(picture.Width / 2, picture.Height - 20).Alpha);
    }

    [Fact]
    public void The_cells_of_a_table_are_no_diagram()
    {
        var path = Drawn(fx.NewFolder(), (canvas, ink) =>
            {
                for (var i = 0; i < 6; i++)
                    canvas.DrawRect(90 + i % 3 * 130, 200 + i / 3 * 60, 130, 60, ink);
            }, ("Mot", 110, 235), ("Hai", 240, 235), ("Ba", 370, 235), ("Bon", 110, 295));

        var (text, pictures, tables) = ReadDrawn(path);

        Assert.Equal(1, tables);
        Assert.Empty(pictures);
        Assert.Contains("Bon", text);
    }

    [Fact]
    public void A_black_emblem_over_a_bodys_name_is_kept_and_takes_its_room()
    {
        var path = Drawn(fx.NewFolder(), (canvas, ink) =>
            {
                for (var r = 6; r <= 34; r += 4)
                    canvas.DrawCircle(125, 80, r, ink);
            }, ("BAN CHU TICH NUOC", 72, 135), ("CONG HOA XA HOI", 330, 120), ("Doc lap - Tu do", 335, 136));

        var document = PdfDocumentReader.ReadWithOcrLayer(path, Path.Combine(fx.NewFolder(), "media"), layout: true);

        var blocks = document.Sections.SelectMany(s => s.Blocks).ToList();
        var emblem = Assert.Single(AllBlocks(blocks).OfType<HParagraph>().SelectMany(p => p.Inlines).OfType<HImage>());
        Assert.Null(emblem.Anchor);
        Assert.Contains("CHU TICH NUOC", Text(blocks));
        // Over the name as on the paper, not at the edge of the text.
        var holder = AllBlocks(blocks).OfType<HParagraph>().Single(p => p.Inlines.Contains(emblem));
        Assert.True(holder.Format.Align == HAlign.Center || holder.Format.Left > 0);
    }

    /// <summary>A round black seal of 110 pt around the given centre: two rings, and strokes between and inside them.</summary>
    private static void Seal(SKCanvas canvas, float x, float y)
    {
        using var ring = new SKPaint { Color = new SKColor(35, 35, 35), Style = SKPaintStyle.Stroke, StrokeWidth = 2, IsAntialias = true };
        canvas.DrawCircle(x, y, 54, ring);
        canvas.DrawCircle(x, y, 36, ring);
        for (var r = 6; r < 30; r += 6)
            canvas.DrawCircle(x, y, r, ring);
        for (var a = 0; a < 360; a += 15)
        {
            var (sin, cos) = Math.SinCos(a * Math.PI / 180);
            canvas.DrawLine(x + (float)(41 * cos), y + (float)(41 * sin), x + (float)(49 * cos), y + (float)(49 * sin), ring);
        }
    }

    [Theory]
    [InlineData(100, true)]
    [InlineData(420, false)] // over a signature: the signer's title is read through it
    public void A_black_seal_over_the_title_is_taken_off_what_tesseract_reads(int y, bool removed)
    {
        const float scale = 200f / 72;
        using var bitmap = new SKBitmap((int)(595 * scale), (int)(842 * scale), SKColorType.Rgba8888, SKAlphaType.Opaque);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.White);
            canvas.Scale(scale);
            using var print = new SKPaint { Color = SKColors.Black };
            // Dense print, which is dark along any circle too, and a title line that starts under the seal.
            for (var line = 0; line < 40; line++)
            {
                for (var x = 250; x < 520; x += 3)
                    canvas.DrawRect(x, 20 + line * 17, 1.5f, 9, print);
            }
            canvas.DrawRect(150, y, 90, 8, print);
            Seal(canvas, 170, y);
        }
        int Ink(int x0, int x1, int y0, int y1)
        {
            var ink = 0;
            for (var row = (int)(y0 * scale); row < y1 * scale; row++)
            {
                for (var x = (int)(x0 * scale); x < x1 * scale; x++)
                    ink += bitmap.GetPixel(x, row).Red < 100 ? 1 : 0;
            }
            return ink;
        }
        var (print1, seal) = (Ink(234, 530, 10, 720), Ink(120, 220, y - 50, y + 50));

        Assert.Equal(removed, PdfDocumentReader.RemoveSeals(bitmap, 200));

        Assert.Equal(print1, Ink(234, 530, 10, 720)); // no print outside the seal is lost
        Assert.Equal(removed ? 0 : seal, Ink(120, 220, y - 50, y + 50));
    }

    [Fact]
    public void The_title_beside_a_black_seal_keeps_its_lines()
    {
        var words = Enumerable.Range(0, 8).Select(l => (BodyLine, 90.0, 260.0 + l * 18))
            .Append(("NNA", 130, 100)).Append(("LY VAN BAN VA GIAO NOP", 212, 92))
            .Append(("VAO LUU TRU CO QUAN", 235, 107)).Append(("Kem theo so 30 Nghi dinh", 225, 122)).ToArray();
        var path = Drawn(fx.NewFolder(), (canvas, _) => Seal(canvas, 150, 100), words);

        var document = PdfDocumentReader.ReadWithOcrLayer(path, Path.Combine(fx.NewFolder(), "media"), layout: true);

        var blocks = document.Sections.SelectMany(s => s.Blocks).ToList();
        var lines = Text(blocks).Split('\n');
        Assert.Contains("LY VAN BAN VA GIAO NOP", lines);
        Assert.Contains("VAO LUU TRU CO QUAN", lines);
        Assert.Contains("Kem theo so 30 Nghi dinh", lines);
        Assert.DoesNotContain("NNA", Text(blocks)); // read inside the seal: part of its picture
        var seal = Assert.Single(AllBlocks(blocks).OfType<HParagraph>().SelectMany(p => p.Inlines).OfType<HImage>());
        Assert.NotNull(seal.Anchor);
    }

    [Fact]
    public void A_frame_around_text_is_a_table_of_one_cell()
    {
        // The frame leans like a turned sheet's.
        var path = Drawn(fx.NewFolder(), (canvas, ink) =>
            {
                canvas.DrawLine(200, 203, 460, 200, ink);
                canvas.DrawLine(200, 203, 203, 460, ink);
                canvas.DrawLine(460, 200, 463, 457, ink);
                canvas.DrawLine(203, 460, 463, 457, ink);
            }, ("1. Bia va trang dau", 100, 180), ("TEN CO QUAN", 300, 240), ("Tu ngay den ngay", 290, 330), ("Tu so den so", 300, 346), ("2. Noi dung", 100, 500));

        var document = PdfDocumentReader.ReadWithOcrLayer(path, Path.Combine(fx.NewFolder(), "media"), layout: true);

        var table = Assert.Single(document.Sections.SelectMany(s => s.Blocks).OfType<HTable>());
        var cell = Assert.Single(Assert.Single(table.Rows).Cells);
        Assert.Equal("TEN CO QUAN\nTu ngay den ngay\nTu so den so", Text(cell.Blocks));
        Assert.True(cell.Borders is { Left.Style: HBorderStyle.Solid, Right.Style: HBorderStyle.Solid, Top.Style: HBorderStyle.Solid, Bottom.Style: HBorderStyle.Solid });
    }

    [Theory]
    [InlineData("d) O) G) .@ (5)", "(1) (2) (3) (4) (5)")]
    [InlineData("d) O) (7) .@ (5)", "d) O) (7) .@ (5)")] // the number of another column
    [InlineData("d) O) G) .@ x)", "d) O) G) .@ x)")] // none read right
    public void The_row_of_column_numbers_gets_its_numbers_back(string read, string expected)
    {
        var words = "So Ngay Loai Nguoi Ghi".Split(' ').Select((t, i) => (t, 70.0 + i * 90, 225.0))
            .Concat(read.Split(' ').Select((t, i) => (t, 85.0 + i * 90, 265.0))).ToArray();
        var path = Drawn(fx.NewFolder(), (canvas, ink) =>
            {
                for (var i = 0; i < 10; i++)
                    canvas.DrawRect(60 + i % 5 * 90, 200 + i / 5 * 40, 90, 40, ink);
            }, words);

        var document = PdfDocumentReader.ReadWithOcrLayer(path, Path.Combine(fx.NewFolder(), "media"), layout: true);

        var blocks = document.Sections.SelectMany(s => s.Blocks).ToList();
        var table = Assert.Single(blocks.OfType<HTable>());
        Assert.Equal(expected, string.Join(' ', table.Rows[1].Cells.Select(c => Text(c.Blocks))));
        Assert.Equal("", Text(blocks.Where(b => b is not HTable))); // what was read there is not left beside the table
    }

    /// <summary>
    /// A page made of nothing but slanted strokes, whose boxes lie over each other: cutting each out on its own cost the
    /// page again for every one of them.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_page_full_of_strokes_is_kept_as_one_picture(bool coloured)
    {
        var folder = fx.NewFolder();
        using var bitmap = new SKBitmap(595 * Scale, 842 * Scale);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.White);
            using var ink = new SKPaint { Color = coloured ? new SKColor(215, 35, 35) : new SKColor(35, 35, 35), StrokeWidth = 9, IsAntialias = false };
            // Black marks are at most 330 pt across, coloured ones as large as the page.
            var (size, step) = coloured ? (500, 32) : (250, 32);
            for (var top = 20; top + size < 822; top += size + 20)
            {
                for (var left = 20; left + size < 575; left += size + 20)
                {
                    for (var i = -size + 60; i <= size - 60; i += step)
                    {
                        canvas.DrawLine((left + Math.Max(0, i)) * Scale, (top + Math.Max(0, -i)) * Scale,
                            (left + Math.Min(size, size + i)) * Scale, (top + Math.Min(size, size - i)) * Scale, ink);
                    }
                }
            }
        }
        var pdf = new PdfBuilder().NewPage();
        pdf.Picture(SavePng(bitmap, folder, "strokes.png"), 0, 0, 595, 842);
        pdf.Invisible("Noi nhan", 12, pdf.Font(), 70, 835);
        var media = Path.Combine(fx.NewFolder(), "media");

        var watch = System.Diagnostics.Stopwatch.StartNew();
        PdfDocumentReader.ReadWithOcrLayer(pdf.Save(Path.Combine(folder, "strokes.pdf")), media, layout: true);

        var pictures = Directory.GetFiles(media, "*.png");
        Assert.True(pictures.Length == 1, $"{pictures.Length} pictures in {watch.ElapsedMilliseconds} ms");
    }
}
