// How a spreadsheet's PDF is laid out from its Page Setup and content. The range: empty cells painted white (to hide
// the grid) and a title merged far past the table do not widen it, as Excel prints neither ("Báo cáo An Lợi": A:E, not
// to column W); the writers' range is unchanged. The page: Landscape, "Adjust to n %", margins and gridlines as the
// file asks (XLSX, XLS, ODS); CSV keeps narrow margins and a light grid.

using TsuFiles.Engines.Hwp.Hwpx;
using TsuFiles.Engines.Office;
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

    // ───────────────────────── Gridlines and margins ─────────────────────────

    private static HTable Table(Workbook book) => SheetDocument.Build(book).Sections.Single().Blocks.OfType<HTable>().Single();

    [Fact]
    public void Xlsx_grid_prints_only_when_page_setup_asks()
    {
        var without = XlsxReader.Read(Xlsx("", ""));
        var with = XlsxReader.Read(Xlsx("", "<printOptions gridLines=\"1\"/>"));

        Assert.False(without.Sheets.Single().PrintGridLines);
        Assert.True(with.Sheets.Single().PrintGridLines);
        // A cell with no border of its own: nothing printed, as Excel does, or the light grid.
        Assert.Equal(HBorder.None, Table(without).Rows[0].Cells[0].Borders!.Value.Left);
        Assert.Equal(HBorderStyle.None, Table(without).Borders!.Value.Top.Style);
        Assert.Equal(HBorderStyle.Solid, Table(with).Rows[0].Cells[0].Borders!.Value.Left.Style);
    }

    [Fact]
    public void Csv_keeps_the_light_grid()
    {
        var path = Path.Combine(fx.NewFolder(), "so-lieu.csv");
        File.WriteAllText(path, "Nội dung,Số\nA,1\n");
        var book = CsvFormat.Read(path);

        Assert.Null(book.Sheets.Single().PrintGridLines);
        Assert.Equal(HBorderStyle.Solid, Table(book).Rows[0].Cells[0].Borders!.Value.Left.Style);
        Assert.Equal(2268, SheetDocument.Build(book).Sections.Single().Page!.Left); // 8 mm without margins of its own
    }

    [Fact]
    public void Xlsx_margins_set_the_page()
    {
        var path = Xlsx("", "<pageMargins left=\"1\" right=\"0.5\" top=\"1\" bottom=\"0.8\" header=\"0.4\" footer=\"0.3\"/>");
        Assert.Equal(new PageMargins(1, 0.5, 1, 0.8, 0.4, 0.3), XlsxReader.Read(path).Sheets.Single().Margins);

        var (page, _) = Layout(path);
        Assert.Equal(7200, page.Left);
        Assert.Equal(3600, page.Right);
        Assert.Equal(2880, page.Top);        // to the header text: 0.4 in
        Assert.Equal(7200 - 2880, page.Header); // the table starts at the 1 in top margin
        Assert.Equal(2160, page.Bottom);
        Assert.Equal(5760 - 2160, page.Footer);
    }

    [Theory]
    [InlineData("<pageMargins left=\"-3\" right=\"NaN\" top=\"99\" bottom=\"0.5\" header=\"0.3\" footer=\"0.3\"/>")]
    [InlineData("<pageMargins left=\"3\" right=\"3\" top=\"0.5\" bottom=\"0.5\" header=\"0.3\" footer=\"0.3\"/>")]
    public void Odd_margins_still_leave_room_for_the_table(string margins)
    {
        var (page, _) = Layout(Xlsx("", margins));
        Assert.True(page.Left >= 0 && page.Right >= 0 && page.Top >= 0 && page.Header >= 0);
        Assert.True(page.TextWidth >= page.Width / 3 - 1);
    }

    [Fact]
    public void Xls_print_settings_come_from_its_records()
    {
        var book = new XlsBuilder();
        static byte[] Inches(double value) => BitConverter.GetBytes(value);
        var setup = new List<byte>();
        foreach (var value in new[] { 9, 80, 5, 1, 1, 0x0080, 600, 600 }) // A4, 80 %, page 5, fit 1x1, landscape + use start page, dpi
            setup.AddRange(XlsBuilder.U16(value));
        setup.AddRange(Inches(0.5));
        setup.AddRange(Inches(0.4));
        setup.AddRange(XlsBuilder.U16(1));
        var header = new List<byte>(XlsBuilder.U16(10)) { 1 };
        header.AddRange(System.Text.Encoding.Unicode.GetBytes("&CTrang &P"));
        book.Sheet("In").Text(0, 0, "Nội dung").Number(0, 1, 1)
            .Record(0x002B, XlsBuilder.U16(1))   // PRINTGRIDLINES
            .Record(0x0026, Inches(1.25))        // LEFTMARGIN
            .Record(0x0029, Inches(0.9))         // BOTTOMMARGIN
            .Record(0x00A1, [.. setup])          // SETUP
            .Record(0x0014, [.. header]);        // HEADER
        var sheet = XlsReader.Read(book.Save(Path.Combine(fx.NewFolder(), "in.xls"))).Sheets.Single();

        Assert.True(sheet.PrintGridLines);
        Assert.True(sheet.Landscape);
        Assert.Equal(80, sheet.PrintScale);
        Assert.Equal(5, sheet.FirstPageNumber);
        Assert.Equal(new PageMargins(1.25, 0.7, 0.75, 0.9, 0.5, 0.4), sheet.Margins);
        Assert.Equal("&CTrang &P", sheet.Header);
    }

    [Fact]
    public void Xls_fitted_to_pages_drops_the_percentage()
    {
        var setup = new List<byte>();
        foreach (var value in new[] { 9, 80, 1, 1, 1, 0x0002, 600, 600 }) // portrait
            setup.AddRange(XlsBuilder.U16(value));
        setup.AddRange(new byte[18]);
        var book = new XlsBuilder();
        book.Sheet("In").Text(0, 0, "x").Record(0x0081, XlsBuilder.U16(0x0100)).Record(0x00A1, [.. setup]); // WSBOOL fFitToPage
        var sheet = XlsReader.Read(book.Save(Path.Combine(fx.NewFolder(), "vua.xls"))).Sheets.Single();

        Assert.Null(sheet.PrintScale);
        Assert.False(sheet.Landscape);
        Assert.False(sheet.PrintGridLines);
    }

    [Fact]
    public void Ods_page_style_sets_grid_orientation_scale_and_margins()
    {
        const string table = "<style:style style:name=\"ta1\" style:family=\"table\" style:master-page-name=\"In\"><style:table-properties table:display=\"true\"/></style:style>";
        const string layout = "<style:page-layout style:name=\"pm1\"><style:page-layout-properties fo:margin-left=\"2.54cm\" fo:margin-right=\"1in\" " +
                              "fo:margin-top=\"0.5in\" fo:margin-bottom=\"0.5in\" style:print-orientation=\"landscape\" style:scale-to=\"75%\" " +
                              "style:print=\"grid objects charts\"/><style:header-style><style:header-footer-properties fo:min-height=\"0.25in\" " +
                              "fo:margin-bottom=\"0.25in\"/></style:header-style></style:page-layout>";
        const string master = "<style:master-page style:name=\"In\" style:page-layout-name=\"pm1\"><style:header><text:p>x</text:p></style:header></style:master-page>";
        var path = OdsBuilder.Save(Path.Combine(fx.NewFolder(), "in.ods"), table,
            "<table:table table:name=\"In\" table:style-name=\"ta1\"><table:table-row><table:table-cell office:value-type=\"string\"><text:p>A</text:p></table:table-cell></table:table-row></table:table>",
            pageStyles: layout, masterStyles: master);

        var sheet = SpreadsheetConverter.Read(path, "ods").Sheets.Single();

        Assert.True(sheet.PrintGridLines);
        Assert.True(sheet.Landscape);
        Assert.Equal(75, sheet.PrintScale);
        var margins = sheet.Margins!.Value;
        Assert.Equal(1, margins.Left, 3);
        Assert.Equal(1, margins.Right, 3);
        Assert.Equal(0.5, margins.Header, 3);
        Assert.Equal(1, margins.Top, 3); // 0.5 in to the header, its 0.25 in and the 0.25 in below it
        Assert.Equal(0.5, margins.Bottom, 3); // no footer shown
    }

    [Fact]
    public void Ods_without_a_page_style_prints_no_grid()
    {
        var path = OdsBuilder.Save(Path.Combine(fx.NewFolder(), "tron.ods"), "",
            "<table:table table:name=\"A\"><table:table-row><table:table-cell office:value-type=\"string\"><text:p>A</text:p></table:table-cell></table:table-row></table:table>");
        var sheet = SpreadsheetConverter.Read(path, "ods").Sheets.Single();
        Assert.False(sheet.PrintGridLines);
        Assert.Null(sheet.Margins);
    }
}
