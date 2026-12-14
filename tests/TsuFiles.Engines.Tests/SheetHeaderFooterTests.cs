// Excel page headers and footers on the PDF of a spreadsheet: the code string is read from XLSX, parsed into left,
// centre and right parts with page numbers, and printed on every page (TG5: "Báo cáo An Lợi" lacked
// "Phụ lục số liệu …" and "Page 2"). ODS page styles' headers and footers are turned into the same codes.

using TsuFiles.Core.Conversion;
using TsuFiles.Core.Presets;
using TsuFiles.Engines.Hwp.Hwpx;
using TsuFiles.Engines.Office;
using TsuFiles.Engines.Office.Sheets;
using UglyToad.PdfPig;
using static TsuFiles.Engines.Tests.XlsxBuilder;

namespace TsuFiles.Engines.Tests;

public class SheetHeaderFooterTests(EngineFixture fx) : IClassFixture<EngineFixture>
{
    private static readonly DateTime Now = new(2026, 12, 14, 9, 5, 0);

    private static List<object> Parts(HBlock? block) => block switch
    {
        HParagraph p => [Describe(p)],
        HTable t => [.. t.Rows.Single().Cells.Select(c => Describe((HParagraph)c.Blocks.Single()))],
        _ => [],
    };

    private static string Describe(HParagraph paragraph) =>
        $"{paragraph.Format.Align}:" + string.Concat(paragraph.Inlines.Select(i => i switch
        {
            HText t => t.Text,
            HField { Kind: HFieldKind.PageNumber } => "{P}",
            HField { Kind: HFieldKind.TotalPages } => "{N}",
            _ => "?",
        }));

    [Fact]
    public void Three_parts_become_a_row_of_three_cells()
    {
        var block = SheetHeaderFooter.Block("&LPhụ lục số liệu&CPage &P of &N&RXã Núi Cấm", "So lieu", null, 1, 30000, Now);

        var table = Assert.IsType<HTable>(block);
        Assert.Equal(HBorders.Empty, table.Borders);
        Assert.Equal(30000, table.ColumnWidths!.Sum());
        Assert.Equal(["Left:Phụ lục số liệu", "Center:Page {P} of {N}", "Right:Xã Núi Cấm"], Parts(block));
    }

    [Fact]
    public void Without_a_centre_part_the_sides_share_by_length()
    {
        var table = Assert.IsType<HTable>(SheetHeaderFooter.Block("&LPhụ lục số liệu kèm Kế hoạch xã Núi Cấm&RXã Núi Cấm", "x", null, 1, 30000, Now));
        Assert.Equal(2, table.ColumnCount);
        Assert.Equal(30000, table.ColumnWidths!.Sum());
        Assert.True(table.ColumnWidths![0] > 2 * table.ColumnWidths![1]);
        Assert.True(table.ColumnWidths![1] >= 30000 * 0.2 - 1);
    }

    [Theory]
    [InlineData("&CPage &P", "Center:Page {P}")]
    [InlineData("Trang &P", "Center:Trang {P}")] // text before any section code is centred
    [InlineData("&R&A - &D &T", "Right:So lieu - 14/12/2026 09:05")]
    [InlineData("&LA && B", "Left:A & B")]
    [InlineData("&L&\"Times New Roman,Bold\"&14Tiêu đề&F&G", "Left:Tiêu đề")] // font, file name and picture print nothing
    [InlineData("&CTrang &P+1", "Center:Trang {P}")]
    public void One_part_is_an_aligned_paragraph(string code, string expected)
    {
        Assert.Equal([expected], Parts(SheetHeaderFooter.Block(code, "So lieu", null, 1, 30000, Now)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("&L&C&R")]
    [InlineData("&G&F&Z")]
    public void Nothing_to_print_is_no_block(string? code)
    {
        Assert.Null(SheetHeaderFooter.Block(code, "x", null, 1, 30000, Now));
    }

    [Fact]
    public void Formatting_codes_switch_bold_size_and_colour_and_scale_with_the_sheet()
    {
        var paragraph = Assert.IsType<HParagraph>(SheetHeaderFooter.Block("&C&B&16&KFF0000Đỏ&B thường", "x", "Times New Roman", 0.5, 30000, Now));
        var runs = paragraph.Inlines.OfType<HText>().ToList();

        Assert.Equal("Đỏ", runs[0].Text);
        Assert.True(runs[0].Format.Bold);
        Assert.Equal(800, runs[0].Format.Size); // 16 pt at half size
        Assert.Equal("#FF0000", runs[0].Format.Color);
        Assert.Equal("Times New Roman", runs[0].Format.Font);
        Assert.Null(runs[1].Format.Bold);
        Assert.Equal(" thường", runs[1].Text);
    }

    [Fact]
    public void Broken_codes_do_not_throw()
    {
        foreach (var code in new[] { "&", "&K12", "&\"Arial", "&999x", "&P+", new string('&', 5000) })
            _ = SheetHeaderFooter.Block(code, "x", null, 1, 30000, Now);
    }

    private static string Workbook(string folder, string headerFooter, int rows = 3)
    {
        var xlsx = new XlsxBuilder();
        var body = string.Concat(Enumerable.Range(1, rows).Select(r => Row(r, xlsx.Text($"A{r}", $"Dòng {r}"), Number($"B{r}", r))));
        xlsx.Sheet("Số liệu", body, after: headerFooter);
        return xlsx.Save(Path.Combine(folder, "bao-cao.xlsx"));
    }

    [Fact]
    public void Xlsx_header_and_footer_go_on_the_section()
    {
        var path = Workbook(fx.NewFolder(),
            "<pageSetup useFirstPageNumber=\"1\" firstPageNumber=\"3\"/>" +
            "<headerFooter differentFirst=\"1\"><oddHeader>&amp;LPhụ lục&amp;RXã Núi Cấm</oddHeader>" +
            "<oddFooter>&amp;CPage &amp;P</oddFooter><firstFooter>&amp;CBìa</firstFooter></headerFooter>");

        var sheet = Assert.Single(XlsxReader.Read(path).Sheets);
        Assert.Equal("&LPhụ lục&RXã Núi Cấm", sheet.Header);
        Assert.Equal("&CPage &P", sheet.Footer);
        Assert.True(sheet.DifferentFirst);
        Assert.Null(sheet.FirstHeader);
        Assert.Equal(3, sheet.FirstPageNumber);

        var section = SheetDocument.Build(XlsxReader.Read(path)).Sections.Single();
        var header = Assert.IsType<HTable>(section.Headers.Single().Blocks.Single());
        Assert.Equal(["Left:Phụ lục", "Right:Xã Núi Cấm"], Parts(header)); // no centre part: two cells
        Assert.True(header.ColumnWidths![1] > header.ColumnWidths[0]); // the longer right part gets more room
        Assert.Equal(["Center:Page {P}"], Parts(section.Footers.Single().Blocks.Single()));
        Assert.True(section.HideFirstHeader); // a different first page with no first header
        Assert.False(section.HideFirstFooter); // its footer is kept: a first footer can't be set apart
        Assert.Equal(3, section.StartPageNumber);
        Assert.True(section.Page!.Header > 1134 && section.Page.Footer > 1134); // room grew past the 4 mm without them
    }

    [Fact]
    public void A_sheet_without_them_keeps_its_page()
    {
        var section = SheetDocument.Build(XlsxReader.Read(Workbook(fx.NewFolder(), ""))).Sections.Single();
        Assert.Empty(section.Headers);
        Assert.Empty(section.Footers);
        Assert.Equal(1134, section.Page!.Header);
        Assert.Null(section.StartPageNumber);
    }

    private string Ods(string master, string textStyles = "", string cellStyles = "")
    {
        const string table = "<style:style style:name=\"ta1\" style:family=\"table\" style:master-page-name=\"In\"><style:table-properties table:display=\"true\"/></style:style>";
        return OdsBuilder.Save(Path.Combine(fx.NewFolder(), "in.ods"), table,
            "<table:table table:name=\"Số liệu\" table:style-name=\"ta1\"><table:table-row><table:table-cell office:value-type=\"string\"><text:p>A</text:p></table:table-cell></table:table-row></table:table>",
            styles: cellStyles, pageStyles: textStyles,
            masterStyles: $"<style:master-page style:name=\"In\" style:page-layout-name=\"pm1\">{master}</style:master-page>");
    }

    [Fact]
    public void Ods_calc_default_header_and_footer_print_the_sheet_name_and_page()
    {
        // What a new LibreOffice Calc file saves in its Default page style (Vietnamese UI).
        var path = Ods("<style:header><text:p><text:sheet-name>???</text:sheet-name></text:p></style:header>" +
                       "<style:header-left style:display=\"false\"/><style:header-first style:display=\"false\"/>" +
                       "<style:footer><text:p>Trang <text:page-number>1</text:page-number></text:p></style:footer>");

        var sheet = SpreadsheetConverter.Read(path, "ods").Sheets.Single();
        Assert.Equal("&C&010&A", sheet.Header);
        Assert.Equal("&C&010Trang &P", sheet.Footer);
        Assert.False(sheet.DifferentFirst);

        var section = SheetDocument.Build(SpreadsheetConverter.Read(path, "ods")).Sections.Single();
        Assert.Equal(["Center:Số liệu"], Parts(section.Headers.Single().Blocks.Single()));
        Assert.Equal(["Center:Trang {P}"], Parts(section.Footers.Single().Blocks.Single()));
        var size = ((HParagraph)section.Footers.Single().Blocks.Single()).Inlines.OfType<HText>().First().Format.Size;
        Assert.Equal(1000, size); // Calc's 10 pt, not Excel's 11
    }

    [Fact]
    public void Ods_regions_fields_and_span_formats_become_excel_codes()
    {
        const string textStyles = "<style:style style:name=\"T1\" style:family=\"text\"><style:text-properties fo:font-weight=\"bold\" fo:font-size=\"12pt\" fo:color=\"#c00000\"/></style:style>";
        var path = Ods("<style:header><style:region-left><text:p>Phụ lục &amp; <text:span text:style-name=\"T1\">số 1</text:span></text:p></style:region-left>" +
                       "<style:region-right><text:p><text:date>14/12/2026</text:date><text:s text:c=\"2\"/><text:file-name>a.ods</text:file-name></text:p></style:region-right></style:header>" +
                       "<style:footer style:display=\"false\"><text:p>ẩn</text:p></style:footer>" +
                       "<style:footer-first><style:region-center><text:p>Bìa <text:page-number>1</text:page-number>/<text:page-count>3</text:page-count></text:p></style:region-center></style:footer-first>",
            textStyles);

        var sheet = SpreadsheetConverter.Read(path, "ods").Sheets.Single();
        Assert.Equal("&L&010Phụ lục && &B&012&KC00000số 1&R&B&010&K000000&D  ", sheet.Header);
        Assert.Null(sheet.Footer);
        Assert.True(sheet.DifferentFirst);
        Assert.Equal(sheet.Header, sheet.FirstHeader); // no first header of its own: the same as the others
        Assert.Equal("&C&010Bìa &P/&N", sheet.FirstFooter);

        var block = SheetHeaderFooter.Block(sheet.Header, sheet.Name, null, 1, 30000, Now);
        Assert.Equal(["Left:Phụ lục & số 1", "Right:14/12/2026  "], Parts(block));
        var bold = ((HParagraph)((HTable)block!).Rows[0].Cells[0].Blocks.Single()).Inlines.OfType<HText>().Last();
        Assert.Equal(("số 1", true, 1200, "#C00000"), (bold.Text, bold.Format.Bold == true, bold.Format.Size, bold.Format.Color));
    }

    [Fact]
    public void Ods_without_header_text_has_none()
    {
        var sheet = SpreadsheetConverter.Read(Ods("<style:header><text:p/></style:header><style:footer><style:region-left><text:p>  </text:p></style:region-left></style:footer>"), "ods").Sheets.Single();
        Assert.Null(sheet.Header);
        Assert.Null(sheet.Footer);
        Assert.False(sheet.DifferentFirst);
    }

    [Fact]
    public async Task The_pdf_prints_them_on_every_page()
    {
        var available = fx.Converters.Where(c => fx.Catalog.StatusOf(c).IsAvailable).Select(c => c.Id).ToHashSet();
        Assert.SkipUnless(available.Contains("rhwp") && !available.Contains("libreoffice") && !available.Contains("msoffice"),
            "needs the built-in rhwp route");
        var path = Workbook(fx.NewFolder(),
            "<rowBreaks count=\"1\" manualBreakCount=\"1\"><brk id=\"2\" max=\"16383\" man=\"1\"/></rowBreaks>" +
            "<headerFooter><oddHeader>&amp;LPhụ lục số liệu&amp;RXã Núi Cấm</oddHeader><oddFooter>&amp;CTrang &amp;P / &amp;N</oddFooter></headerFooter>");

        var job = await fx.ConvertAsync([path], new Preset { TargetFormat = "pdf" });

        var file = Assert.Single(job.Files);
        Assert.Equal(FileState.Done, file.State);
        using var pdf = PdfDocument.Open(Assert.Single(file.Outputs));
        Assert.Equal(2, pdf.NumberOfPages);
        foreach (var page in pdf.GetPages())
        {
            // Letters without spaces: PdfPig finds no space after a letter beyond Latin-1 here (docs/PLAN.md TG5).
            var text = string.Concat(page.Letters.Select(l => l.Value).Where(v => !string.IsNullOrWhiteSpace(v)));
            Assert.Contains("Phụlụcsốliệu", text);
            Assert.Contains("XãNúiCấm", text);
            Assert.Contains($"Trang{page.Number}/2", text);
        }
    }
}
