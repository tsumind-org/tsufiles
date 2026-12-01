// PDFs whose font is left out of the file, as Microsoft Excel and Word print them ("Times New Roman" with /Widths and a
// font descriptor but no font program): PdfPig gives every letter the font's whole bounding box, which made words reach
// over the next column's rule (PDF → XLSX found no table) and joined a date and the name in the next cell into one word.
// And in the exact layout (PDF → DOCX), text on both sides of a table's vertical rule goes in separate text boxes.

using System.Globalization;
using System.Text;
using TsuFiles.Engines.Hwp.Hwpx;
using TsuFiles.Engines.Pdf;

namespace TsuFiles.Engines.Tests;

public class PdfMissingFontTests(EngineFixture fx) : IClassFixture<EngineFixture>
{
    private const double PageHeight = 842;

    /// <summary>
    /// A one-page A4 PDF in a font that isn't embedded: a ruled table of four rows and three columns, the header
    /// "STT | Ngay | Nguoi ky" and rows "01 | 17/11/2026 | Tran Van" (02, 03 alike), each date ending 4 pt before the rule
    /// and each name starting 4 pt after it. Letters are 0.5 em wide (/Widths 500); the font's bounding box is 2.57 em.
    /// </summary>
    private static string MissingFontTable(string folder)
    {
        var content = new StringBuilder();
        void Rule(double x1, double y1, double x2, double y2) =>
            content.Append(CultureInfo.InvariantCulture, $"0.5 w {x1} {PageHeight - y1} m {x2} {PageHeight - y2} l S\n");
        void Text(string text, double x, double y) =>
            content.Append(CultureInfo.InvariantCulture, $"BT /F1 12 Tf 1 0 0 1 {x} {PageHeight - y} Tm ({text}) Tj ET\n");

        double[] columns = [50, 100, 170, 300];
        double[] rows = [100, 120, 140, 160, 180];
        foreach (var y in rows)
            Rule(columns[0], y, columns[^1], y);
        foreach (var x in columns)
            Rule(x, rows[0], x, rows[^1]);
        Text("STT", 55, 115);
        Text("Ngay", 105, 115);
        Text("Nguoi ky", 175, 115);
        for (var row = 1; row <= 3; row++)
        {
            var y = 115 + 20 * row;
            Text($"0{row}", 55, y);
            Text("17/11/2026", 106, y); // 10 letters × 6 pt: ends at 166, 4 pt before the rule at 170
            Text("Tran Van", 174, y);
        }

        var widths = string.Join(' ', Enumerable.Repeat("500", 95));
        var stream = Encoding.ASCII.GetBytes(content.ToString());
        string[] objects =
        [
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 4 0 R >> >> /Contents 6 0 R >>",
            $"<< /Type /Font /Subtype /TrueType /BaseFont /Times#20New#20Roman /Encoding /WinAnsiEncoding /FirstChar 32 /LastChar 126 /Widths [{widths}] /FontDescriptor 5 0 R >>",
            "<< /Type /FontDescriptor /FontName /Times#20New#20Roman /Flags 34 /FontBBox [-568 -307 2000 1007] /ItalicAngle 0 /Ascent 891 /Descent -216 /CapHeight 693 /StemV 80 >>",
        ];
        var pdf = new MemoryStream();
        void Write(string text) => pdf.Write(Encoding.ASCII.GetBytes(text));
        var offsets = new List<long>();
        Write("%PDF-1.5\n");
        for (var i = 0; i < objects.Length; i++)
        {
            offsets.Add(pdf.Position);
            Write($"{i + 1} 0 obj\n{objects[i]}\nendobj\n");
        }
        offsets.Add(pdf.Position);
        Write($"6 0 obj\n<< /Length {stream.Length} >>\nstream\n");
        pdf.Write(stream);
        Write("\nendstream\nendobj\n");
        var xref = pdf.Position;
        Write($"xref\n0 {offsets.Count + 1}\n0000000000 65535 f \n");
        foreach (var offset in offsets)
            Write($"{offset:D10} 00000 n \n");
        Write($"trailer\n<< /Size {offsets.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");

        var path = Path.Combine(folder, "missing-font.pdf");
        File.WriteAllBytes(path, pdf.ToArray());
        return path;
    }

    private static string CellText(HCell cell) =>
        string.Join(" ", cell.Blocks.OfType<HParagraph>().Select(p => string.Concat(p.Inlines.OfType<HText>().Select(t => t.Text)))).Trim();

    [Fact]
    public void A_table_in_a_font_left_out_of_the_pdf_is_found_and_a_date_stays_out_of_the_next_cell()
    {
        var path = MissingFontTable(fx.NewFolder());

        var document = PdfDocumentReader.Read(path, Path.Combine(fx.NewFolder(), "media"));

        var table = Assert.Single(document.Sections.SelectMany(s => s.Blocks).OfType<HTable>());
        var texts = table.Rows.Select(r => r.Cells.Select(CellText).ToList()).ToList();
        Assert.Equal(["STT", "Ngay", "Nguoi ky"], texts[0]);
        Assert.Equal(4, texts.Count);
        for (var row = 1; row <= 3; row++)
            Assert.Equal([$"0{row}", "17/11/2026", "Tran Van"], texts[row]);
    }

    [Fact]
    public void The_exact_layout_measures_a_word_by_its_letters_not_by_the_missing_fonts_box()
    {
        var path = MissingFontTable(fx.NewFolder());

        var document = PdfDocumentReader.ReadExact(path, Path.Combine(fx.NewFolder(), "media"));

        var boxes = document.Sections.Single().Blocks.OfType<HParagraph>().Single().Inlines.OfType<HTextBox>().ToList();
        string Text(HTextBox box) => string.Concat(box.Blocks.OfType<HParagraph>().SelectMany(p => p.Inlines).OfType<HText>().Select(t => t.Text)).Trim();
        var date = boxes.First(b => Text(b) == "17/11/2026");
        var name = boxes.First(b => Text(b) == "Tran Van");
        // 10 letters of 6 pt from 106 pt: the box is about 60 pt wide (plus a little room), not reaching into the name.
        Assert.InRange(date.Width / 100.0, 60, 75);
        Assert.Equal(17400, name.Anchor!.HorizontalOffset);
    }

    [Fact]
    public void Text_on_both_sides_of_a_tables_vertical_rule_goes_in_separate_text_boxes()
    {
        // Two cells 14 pt apart (less than two ems, which alone would keep them in one text box) with the rule between.
        var pdf = new PdfBuilder().NewPage();
        var font = pdf.Font();
        pdf.Rule(50, 100, 50, 140).Rule(170, 100, 170, 140).Rule(300, 100, 300, 140).Rule(50, 100, 300, 100).Rule(50, 140, 300, 140);
        var left = "Khu gian hang,";
        pdf.Line(left, 10.5, font, 170 - 14 - pdf.Width(left, 10.5, font), 125);
        pdf.Line("Luc luong ANTT", 10.5, font, 172, 125);
        var path = pdf.Save(Path.Combine(fx.NewFolder(), "cells.pdf"));

        var document = PdfDocumentReader.ReadExact(path, Path.Combine(fx.NewFolder(), "media"));

        var boxes = document.Sections.Single().Blocks.OfType<HParagraph>().Single().Inlines.OfType<HTextBox>().ToList();
        string Text(HTextBox box) => string.Concat(box.Blocks.OfType<HParagraph>().SelectMany(p => p.Inlines).OfType<HText>().Select(t => t.Text));
        Assert.Equal(2, boxes.Count);
        Assert.Contains(boxes, b => Text(b).Contains("hang,", StringComparison.Ordinal) && !Text(b).Contains("Luc", StringComparison.Ordinal));
        Assert.Contains(boxes, b => Text(b).StartsWith("Luc", StringComparison.Ordinal) && b.Anchor!.HorizontalOffset == 17200);
    }
}
