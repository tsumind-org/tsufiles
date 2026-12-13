// Spreadsheet cells keep their own font on the way to PDF (TG5): the HWPX the sheet becomes named the template's
// 맑은 고딕 in every slot, so rhwp drew a Vietnamese workbook set in Times New Roman with Malgun Gothic.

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
}
