// How a spreadsheet's PDF is laid out from its Page Setup and content. The range: empty cells painted white (to hide
// the grid) and a title merged far past the table do not widen it, as Excel prints neither ("Báo cáo An Lợi": A:E, not
// to column W); the writers' range is unchanged. The page: Landscape and "Adjust to n %" as the file asks.

using TsuFiles.Engines.Hwp.Hwpx;
using TsuFiles.Engines.Office.Sheets;
using static TsuFiles.Engines.Tests.XlsxBuilder;

namespace TsuFiles.Engines.Tests;

public class SheetPrintSetupTests(EngineFixture fx) : IClassFixture<EngineFixture>
{
    private static Worksheet Sheet(CellStyle edge)
    {
        var sheet = new Worksheet("Số liệu");
        sheet.Set(0, 0, new SheetCell("Tiêu đề", CellStyle.Default));
        sheet.Set(1, 1, new SheetCell("12", CellStyle.Default, IsNumber: true) { Value = 12 });
        sheet.Set(5, 8, new SheetCell("", edge));
        return sheet;
    }

    [Fact]
    public void White_painted_empty_cells_are_left_out_of_print()
    {
        var sheet = Sheet(new CellStyle { Fill = "#FFFFFF" });

        Assert.Equal(new CellRange(0, 0, 1, 1), sheet.PrintRange());
        Assert.Equal(new CellRange(0, 0, 5, 8), sheet.UsedRange()); // XLSX / ODS writers still keep the fill

        var document = SheetDocument.Build(new Workbook { Sheets = { sheet } });
        var table = document.Sections.Single().Blocks.OfType<HTable>().Single();
        Assert.Equal(2, table.ColumnCount);
        Assert.Equal(2, table.Rows.Count);
    }

    [Fact]
    public void A_merged_title_past_the_table_is_cut_at_it()
    {
        var sheet = Sheet(CellStyle.Default);
        sheet.Merges.Add(new CellRange(0, 0, 0, 22)); // A1:W1

        Assert.Equal(new CellRange(0, 0, 1, 1), sheet.PrintRange());
        Assert.Equal(22, sheet.UsedRange()!.Value.Right);
        var title = SheetDocument.Build(new Workbook { Sheets = { sheet } }).Sections.Single().Blocks.OfType<HTable>().Single().Rows[0].Cells[0];
        Assert.Equal(2, title.ColSpan);
    }

    [Theory]
    [InlineData("#FFFF00")] // a coloured fill shows
    [InlineData(null)]      // borders show
    public void Visible_formatting_still_prints(string? fill)
    {
        var style = fill is null
            ? new CellStyle { Bottom = new CellBorder("thin", "#000000") }
            : new CellStyle { Fill = fill };
        Assert.Equal(new CellRange(0, 0, 5, 8), Sheet(style).PrintRange());
    }

    [Fact]
    public void A_sheet_only_painted_white_prints_no_page()
    {
        var sheet = new Worksheet("Trống");
        sheet.Set(3, 3, new SheetCell("", new CellStyle { Fill = "#ffffff" }));
        var other = Sheet(CellStyle.Default);

        Assert.Null(sheet.PrintRange());
        Assert.Single(SheetDocument.Build(new Workbook { Sheets = { sheet, other } }).Sections);
    }

    private string Xlsx(string sheetPr, string pageSetup)
    {
        var xlsx = new XlsxBuilder();
        // Two columns of 20 characters: about 46 mm, far narrower than a portrait page.
        xlsx.Sheet("In", Row(1, xlsx.Text("A1", "Nội dung"), Number("B1", 1)),
            before: sheetPr + "<cols><col min=\"1\" max=\"2\" width=\"20\" customWidth=\"1\"/></cols>", after: pageSetup);
        return xlsx.Save(Path.Combine(fx.NewFolder(), "in.xlsx"));
    }

    private static (HPage Page, int[] Widths) Layout(string path)
    {
        var section = SheetDocument.Build(XlsxReader.Read(path)).Sections.Single();
        return (section.Page!, section.Blocks.OfType<HTable>().Single().ColumnWidths!);
    }

    [Fact]
    public void Landscape_and_a_smaller_scale_are_kept()
    {
        var path = Xlsx("", "<pageSetup paperSize=\"9\" scale=\"85\" orientation=\"landscape\"/>");
        var sheet = XlsxReader.Read(path).Sheets.Single();
        Assert.True(sheet.Landscape);
        Assert.Equal(85, sheet.PrintScale);

        var (page, widths) = Layout(path);
        var (_, full) = Layout(Xlsx("", ""));
        Assert.True(page.Landscape);
        Assert.InRange(widths[0], (int)(full[0] * 0.85) - 1, (int)(full[0] * 0.85) + 1);
    }

    [Theory]
    [InlineData("<sheetPr><pageSetUpPr fitToPage=\"1\"/></sheetPr>", "<pageSetup scale=\"85\" fitToWidth=\"1\"/>")] // fit to pages wins
    [InlineData("", "<pageSetup scale=\"150\"/>")] // larger than 100 % is not kept
    [InlineData("", "<pageSetup orientation=\"portrait\"/>")]
    public void Default_page_otherwise(string sheetPr, string pageSetup)
    {
        var path = Xlsx(sheetPr, pageSetup);
        var (page, widths) = Layout(path);
        var (_, full) = Layout(Xlsx("", ""));

        Assert.False(page.Landscape);
        Assert.Equal(full, widths);
    }

    [Fact]
    public void A_tiny_scale_stops_at_half_size()
    {
        var (_, widths) = Layout(Xlsx("", "<pageSetup scale=\"10\"/>"));
        var (_, full) = Layout(Xlsx("", ""));
        Assert.InRange(widths[0], (int)(full[0] * 0.5) - 1, (int)(full[0] * 0.5) + 1);
    }
}
