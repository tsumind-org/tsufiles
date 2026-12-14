// Spreadsheet cells keep their own font on the way to PDF (TG5): the HWPX the sheet becomes named the template's
// 맑은 고딕 in every slot, so rhwp drew a Vietnamese workbook set in Times New Roman with Malgun Gothic. A rich text
// cell keeps each run's font (an italic line under a bold title), and XLS cells get their font from the FONT records.

using System.IO.Compression;
using System.Xml.Linq;
using TsuFiles.Engines.Hwp.Hwpx;
using TsuFiles.Engines.Office.Sheets;
using static TsuFiles.Engines.Tests.HwpxAssert;

namespace TsuFiles.Engines.Tests;

public class SheetFontTests(EngineFixture fx) : IClassFixture<EngineFixture>
{
    [Theory]
    [InlineData(null, "CỘNG HÒA", null, null)] // the file names no font: the template's stays
    [InlineData("Times New Roman", "CỘNG HÒA XÃ HỘI CHỦ NGHĨA", "Times New Roman", null)]
    [InlineData("Times New Roman", "Привет", "Times New Roman", null)]
    [InlineData("Calibri", "지점별 매출", "Calibri", "맑은 고딕")] // Hangul in a Latin font: an East Asian font draws it, as in Excel
    [InlineData("맑은 고딕", "지점별 매출", "맑은 고딕", null)]
    [InlineData("SimSun", "销售报告", "SimSun", null)]
    public void A_cell_font_goes_to_every_slot_but_the_East_Asian_ones_for_CJK_text_in_a_Latin_font(
        string? font, string text, string? expected, string? eastAsian)
    {
        Assert.Equal((expected, eastAsian), SheetDocument.Fonts(font, text));
    }

    [Fact]
    public void A_Vietnamese_cell_in_Times_New_Roman_is_drawn_in_Times_New_Roman()
    {
        var book = new Workbook();
        var sheet = new Worksheet("DS");
        sheet.Set(0, 0, new SheetCell("CỘNG HÒA XÃ HỘI CHỦ NGHĨA VIỆT NAM", CellStyle.Default with { Bold = true, FontName = "Times New Roman" }));
        sheet.Set(1, 0, new SheetCell("Số 9381", CellStyle.Default));
        book.Sheets.Add(sheet);
        var hwpx = Path.Combine(fx.NewFolder(), "ds.hwpx");

        HwpxWriter.Write(SheetDocument.Build(book), hwpx);

        var run = Xml(hwpx).Descendants(Hp + "run").First(r => r.Element(Hp + "t")?.Value.StartsWith("CỘNG", StringComparison.Ordinal) == true);
        var shape = HeadItem(hwpx, "charPr", (string)run.Attribute("charPrIDRef")!);
        Assert.NotNull(shape.Element(Hh + "bold"));
        var header = Xml(hwpx, "Contents/header.xml");
        string Face(string language) => (string)header.Descendants(Hh + "fontface").Single(f => (string?)f.Attribute("lang") == language)
            .Elements(Hh + "font").Single(f => (string?)f.Attribute("id") == (string?)shape.Element(Hh + "fontRef")!.Attribute(language.ToLowerInvariant())).Attribute("face")!;
        Assert.Equal("Times New Roman", Face("LATIN")); // Vietnamese letters beyond Latin-1
        Assert.Equal("Times New Roman", Face("HANGUL")); // Cyrillic, Greek and the like
    }

    /// <summary>The title cell of a real UBND list: a bold title (the cell's font) and an italic line in a run of its own.</summary>
    private const string RichTitle =
        "<si><r><t xml:space=\"preserve\">DANH SÁCH\n</t></r>" +
        "<r><rPr><i/><sz val=\"14\"/><color rgb=\"FFC00000\"/><rFont val=\"Times New Roman\"/><family val=\"1\"/></rPr><t>(Kèm theo Công văn số 9381/UBND-VHXH)</t></r></si>";

    private string RichXlsx()
    {
        var book = new XlsxBuilder();
        book.Sheet("DS", XlsxBuilder.Row(1, book.Text("A1", "PLACEHOLDER", XlsxBuilder.Header)));
        var path = book.Save(Path.Combine(fx.NewFolder(), "ds.xlsx"));
        using var zip = ZipFile.Open(path, ZipArchiveMode.Update);
        var entry = zip.GetEntry("xl/sharedStrings.xml")!;
        string xml;
        using (var reader = new StreamReader(entry.Open()))
            xml = reader.ReadToEnd();
        entry.Delete();
        using var writer = new StreamWriter(zip.CreateEntry("xl/sharedStrings.xml").Open());
        writer.Write(System.Text.RegularExpressions.Regex.Replace(xml, "<si>.*?PLACEHOLDER.*?</si>", RichTitle));
        return path;
    }

    [Fact]
    public void Rich_text_runs_keep_their_own_font_and_the_cell_text_stays_whole()
    {
        var cell = XlsxReader.Read(RichXlsx()).Sheets[0].Get(0, 0)!;

        Assert.Equal("DANH SÁCH\n(Kèm theo Công văn số 9381/UBND-VHXH)", cell.Text);
        Assert.True(cell.Style.Bold);
        var runs = cell.Runs!;
        Assert.Equal(2, runs.Count);
        Assert.Null(runs[0].Font); // no <rPr>: the cell's bold font
        var italic = runs[1].Font!;
        // <rPr> is a whole font: no <b/> means not bold even in a bold cell.
        Assert.Equal((false, true, 14.0, "Times New Roman", "#C00000"), (italic.Bold, italic.Italic, italic.FontSize, italic.FontName, italic.Color));
    }

    [Fact]
    public void A_plain_shared_string_has_no_runs()
    {
        var book = new XlsxBuilder();
        book.Sheet("DS", XlsxBuilder.Row(1, book.Text("A1", "Số 9381")));
        Assert.Null(XlsxReader.Read(book.Save(Path.Combine(fx.NewFolder(), "plain.xlsx"))).Sheets[0].Get(0, 0)!.Runs);
    }

    [Fact]
    public void An_italic_run_under_a_bold_title_is_drawn_italic_and_not_bold()
    {
        var hwpx = Path.Combine(fx.NewFolder(), "ds.hwpx");

        HwpxWriter.Write(SheetDocument.Build(XlsxReader.Read(RichXlsx())), hwpx);

        XElement Shape(string start)
        {
            var run = Xml(hwpx).Descendants(Hp + "run").First(r => r.Element(Hp + "t")?.Value.StartsWith(start, StringComparison.Ordinal) == true);
            return HeadItem(hwpx, "charPr", (string)run.Attribute("charPrIDRef")!);
        }
        var title = Shape("DANH");
        Assert.NotNull(title.Element(Hh + "bold"));
        Assert.Null(title.Element(Hh + "italic"));
        var line = Shape("(Kèm");
        Assert.Null(line.Element(Hh + "bold"));
        Assert.NotNull(line.Element(Hh + "italic"));
        Assert.Equal("1400", (string?)line.Attribute("height"));
        Assert.Equal("#C00000", (string?)line.Attribute("textColor"));
    }

    [Fact]
    public void Xls_cells_get_their_font_from_the_font_records()
    {
        var xls = new XlsBuilder();
        xls.Sheet("DS").Text(0, 0, "CỘNG HÒA XÃ HỘI CHỦ NGHĨA VIỆT NAM", XlsBuilder.Times).Text(1, 0, "Số 9381");
        var sheet = XlsReader.Read(xls.Save(Path.Combine(fx.NewFolder(), "ds.xls"))).Sheets[0];

        // The XF names font 5, the 5th FONT record: BIFF has no font 4.
        var title = sheet.Get(0, 0)!.Style;
        Assert.Equal((true, true, true, 14.0, "Times New Roman"), (title.Bold, title.Italic, title.Underline, title.FontSize, title.FontName));
        var plain = sheet.Get(1, 0)!.Style;
        Assert.Equal((false, false, 11.0, "Arial"), (plain.Bold, plain.Italic, plain.FontSize, plain.FontName));
    }

    [Fact]
    public void Xls_font_colours_come_from_the_default_palette_or_the_palette_record()
    {
        var xls = new XlsBuilder();
        xls.Sheet("DS").Text(0, 0, "Kính gửi", XlsBuilder.Times).Text(1, 0, "Số 9381");
        var folder = fx.NewFolder();

        // Index 10 is red in Excel's default palette; automatic (0x7FFF) leaves the colour to the viewer.
        var plain = XlsReader.Read(xls.Save(Path.Combine(folder, "mac-dinh.xls"))).Sheets[0];
        Assert.Equal("#FF0000", plain.Get(0, 0)!.Style.Color);
        Assert.Null(plain.Get(1, 0)!.Style.Color);

        // A PALETTE record replaces index 8 onwards: its third colour is index 10.
        var custom = XlsReader.Read(xls.Save(Path.Combine(folder, "bang-mau.xls"), palette: [(0, 0, 0), (255, 255, 255), (0xC0, 0, 0)])).Sheets[0];
        Assert.Equal("#C00000", custom.Get(0, 0)!.Style.Color);
    }

    [Fact]
    public void Ods_spans_keep_their_font_on_top_of_the_cell_font()
    {
        const string styles =
            "<style:style style:name=\"ce1\" style:family=\"table-cell\"><style:text-properties fo:font-weight=\"bold\" fo:font-size=\"13pt\" style:font-name=\"Times New Roman\"/></style:style>" +
            "<style:style style:name=\"T1\" style:family=\"text\"><style:text-properties fo:font-style=\"italic\" fo:font-weight=\"normal\" fo:font-size=\"14pt\"/></style:style>" +
            "<style:style style:name=\"T2\" style:family=\"text\"><style:text-properties fo:color=\"#c00000\"/></style:style>";
        const string tables =
            "<table:table table:name=\"DS\"><table:table-row>" +
            "<table:table-cell table:style-name=\"ce1\" office:value-type=\"string\"><text:p>DANH SÁCH <text:span text:style-name=\"T1\">(Kèm theo <text:span text:style-name=\"T2\">Công văn</text:span>)</text:span></text:p></table:table-cell>" +
            "<table:table-cell table:style-name=\"ce1\" office:value-type=\"string\"><text:p>Số <text:span text:style-name=\"Khong\">9381</text:span></text:p></table:table-cell>" +
            "</table:table-row></table:table>";
        var row = OdsReader.Read(OdsBuilder.Save(Path.Combine(fx.NewFolder(), "ds.ods"), styles, tables)).Sheets[0];

        var cell = row.Get(0, 0)!;
        Assert.Equal("DANH SÁCH (Kèm theo Công văn)", cell.Text);
        Assert.Equal(["DANH SÁCH ", "(Kèm theo ", "Công văn", ")"], cell.Runs!.Select(r => r.Text));
        Assert.Null(cell.Runs![0].Font);
        // A span says only what changes: italic, not bold, 14 pt, still Times New Roman; the inner span adds the colour.
        var italic = cell.Runs[1].Font!;
        Assert.Equal((false, true, 14.0, "Times New Roman", (string?)null), (italic.Bold, italic.Italic, italic.FontSize, italic.FontName, italic.Color));
        Assert.Equal((true, "#C00000"), (cell.Runs[2].Font!.Italic, cell.Runs[2].Font!.Color?.ToUpperInvariant()));
        Assert.Equal(italic, cell.Runs[3].Font);

        // A span whose style is unknown or changes nothing leaves the cell plain.
        Assert.Null(row.Get(0, 1)!.Runs);
        Assert.Equal("Số 9381", row.Get(0, 1)!.Text);
    }

    [Fact]
    public void Cell_lines_are_as_high_as_the_font_natural_line_not_the_160_percent_default()
    {
        var book = new Workbook();
        var sheet = new Worksheet("DS");
        sheet.Set(0, 0, new SheetCell("Căn cứ Luật Tổ chức chính quyền địa phương", CellStyle.Default with { FontName = "Times New Roman", Wrap = true }));
        sheet.Set(1, 0, new SheetCell("Tổng", CellStyle.Default with { FontName = "Calibri" }));
        sheet.Set(2, 0, new SheetCell("지점별 매출", CellStyle.Default));
        book.Sheets.Add(sheet);
        var hwpx = Path.Combine(fx.NewFolder(), "ds.hwpx");

        HwpxWriter.Write(SheetDocument.Build(book), hwpx);

        string Line(string start)
        {
            var paragraph = Xml(hwpx).Descendants(Hp + "p").First(p => p.Elements(Hp + "run").Elements(Hp + "t").FirstOrDefault()?.Value.StartsWith(start, StringComparison.Ordinal) == true);
            var spacing = HeadItem(hwpx, "paraPr", (string)paragraph.Attribute("paraPrIDRef")!).Descendants(Hh + "lineSpacing").First();
            return $"{spacing.Attribute("type")!.Value} {spacing.Attribute("value")!.Value}";
        }
        Assert.Equal("PERCENT 115", Line("Căn cứ"));
        Assert.Equal("PERCENT 122", Line("Tổng"));
        Assert.Equal("PERCENT 130", Line("지점별")); // a font the table does not know
    }
}
