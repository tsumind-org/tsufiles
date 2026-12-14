// Numbers on a spreadsheet's PDF page use Vietnamese separators (TG5, ADR-0013): Excel on a vi-VN Windows prints
// "2.370" and "3,0" where the converter printed "2,370" and "3.0". The cell text the readers keep stays invariant,
// since CSV and other machine-read outputs depend on it.

using TsuFiles.Engines.Hwp.Hwpx;
using TsuFiles.Engines.Office.Sheets;
using static TsuFiles.Engines.Tests.HwpxAssert;

namespace TsuFiles.Engines.Tests;

public class SheetNumberTests(EngineFixture fx) : IClassFixture<EngineFixture>
{
    [Theory]
    [InlineData(2370, "#,##0", "2.370")]
    [InlineData(3, "0.0", "3,0")]
    [InlineData(1234567.891, "#,##0.00", "1.234.567,89")]
    [InlineData(0.125, "0.0%", "12,5%")]
    [InlineData(1500000, "#,##0 \"đồng\"", "1.500.000 đồng")]
    [InlineData(-42.5, "#,##0.0;(#,##0.0)", "(42,5)")]
    [InlineData(3.5, null, "3,5")] // General
    [InlineData(1234.5, null, "1234,5")] // General has no thousands separator, in Excel either
    [InlineData(46370, "dd/mm/yyyy", "14/12/2026")] // dates keep their own separators
    public void Vietnamese_separators_follow_the_format_code(double value, string? format, string expected)
    {
        Assert.Equal(expected, new NumberFormatter(culture: NumberFormatter.Vietnamese).Format(value, format));
    }

    [Fact]
    public void The_default_formatter_stays_invariant()
    {
        Assert.Equal("2,370.50", new NumberFormatter().Format(2370.5, "#,##0.00"));
        Assert.Equal("3.5", NumberFormatter.General(3.5));
    }

    [Fact]
    public void A_shared_formatter_is_safe_across_threads()
    {
        var formatter = new NumberFormatter(culture: NumberFormatter.Vietnamese);
        var results = Enumerable.Range(0, 2000).AsParallel()
            .Select(i => formatter.Format(1000 + (i % 7), $"#,##0.{new string('0', i % 5 + 1)}"))
            .ToList();
        Assert.All(results, text => Assert.StartsWith("1.00", text, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("2,370", 2370.0, "#,##0", "2.370")] // the reader's own text: localised
    [InlineData("3.5", 3.5, null, "3,5")]
    [InlineData("3.0", 3.0, null, "3.0")] // a CSV field as written in the file
    [InlineData("2.370", 2370.0, "#,##0", "2.370")] // an ODS cell's text, already as its author saw it
    public void A_cell_shows_Vietnamese_separators_only_for_text_the_reader_formatted(string text, double value, string? format, string expected)
    {
        var cell = new SheetCell(text, CellStyle.Default, IsNumber: true) { Value = value, NumberFormat = format };
        Assert.Equal(expected, SheetDocument.Shown(cell));
    }

    [Fact]
    public void Booleans_text_and_rich_text_are_shown_as_they_are()
    {
        Assert.Equal("TRUE", SheetDocument.Shown(new SheetCell("TRUE", CellStyle.Default, IsNumber: true) { Value = 1, IsBoolean = true }));
        Assert.Equal("1.5", SheetDocument.Shown(new SheetCell("1.5", CellStyle.Default)));
    }

    [Fact]
    public void A_number_reaches_the_page_with_Vietnamese_separators()
    {
        var book = new Workbook();
        var sheet = new Worksheet("Báo cáo");
        sheet.Set(0, 0, new SheetCell("Tổng", CellStyle.Default));
        sheet.Set(0, 1, new SheetCell(new NumberFormatter().Format(2370, "#,##0"), CellStyle.Default, IsNumber: true) { Value = 2370, NumberFormat = "#,##0" });
        sheet.Set(1, 1, new SheetCell(NumberFormatter.General(3.25), CellStyle.Default, IsNumber: true) { Value = 3.25 });
        book.Sheets.Add(sheet);
        var hwpx = Path.Combine(fx.NewFolder(), "bc.hwpx");

        HwpxWriter.Write(SheetDocument.Build(book), hwpx);

        var texts = Xml(hwpx).Descendants(Hp + "t").Select(t => t.Value).ToList();
        Assert.Contains("2.370", texts);
        Assert.Contains("3,25", texts);
        Assert.DoesNotContain("2,370", texts);
    }
}
