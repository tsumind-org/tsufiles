// XLS without Excel or LibreOffice: read in-process with what the cells show, values and number formats, converted to
// XLSX keeping real numbers, and to PDF. Inputs come from XlsBuilder and XlsxBuilder.

using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using TsuFiles.Core.Conversion;
using TsuFiles.Core.Presets;
using TsuFiles.Engines.Office;
using TsuFiles.Engines.Office.Sheets;

namespace TsuFiles.Engines.Tests;

public class SpreadsheetFormatTests(EngineFixture fx) : IClassFixture<EngineFixture>
{
    private static readonly XNamespace S = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

    /// <summary>1 October 2026 as an Excel serial date.</summary>
    private const double October1 = 46296;

    private static readonly string[] OptionalEngines = ["libreoffice"];

    private RoutePlanner BuiltInPlanner(params string[] assumeInstalled) =>
        new ConverterCatalog(fx.Converters.Where(c => !OptionalEngines.Contains(c.Id))) { Priority = fx.Catalog.Priority }
            .CreatePlanner(assumeInstalled);

    private async Task<IReadOnlyList<string>> ConvertAsync(string input, string target)
    {
        var job = await fx.ConvertAsync([input], new Preset { TargetFormat = target });
        Assert.True(job.State == JobState.Completed, string.Join("; ", job.Files.Select(f => $"{f.ErrorKey} {f.ErrorDetail}")));
        return [.. job.Outputs];
    }

    /// <summary>
    /// "매출": centred title merged over four columns, number / date / percent / time formats, a boolean, an error,
    /// custom widths, a hidden row and column, a taller row; "비밀" is hidden; "메모" holds a line break.
    /// </summary>
    /// <param name="filler">Rows of numbers added to "메모": files under 4 KB keep the workbook in the compound
    /// file's mini stream, bigger ones in regular sectors.</param>
    private static string SalesXls(string folder, int filler = 0)
    {
        var xls = new XlsBuilder();
        xls.Sheet("매출")
            .Text(0, 0, "지점별 매출", XlsBuilder.Centered).Merge(0, 0, 0, 3)
            .Text(1, 0, "지점").Text(1, 1, "매출").Text(1, 2, "일자").Text(1, 3, "성장률")
            .Text(2, 0, "서울 강남").Number(2, 1, 1350000, XlsBuilder.Won).Number(2, 2, October1, XlsBuilder.Date).Number(2, 3, 0.128, XlsBuilder.Percent)
            .Text(2, 4, "숨긴 열")
            .Text(3, 0, "부산 서면").Number(3, 1, 870000, XlsBuilder.Won).Number(3, 2, October1 + 1, XlsBuilder.Date).Number(3, 3, 0.09, XlsBuilder.Percent)
            .Text(4, 0, "합계").Number(4, 1, 2220000, XlsBuilder.Won).Bool(4, 2, true).Error(4, 3, 0x07)
            .Text(5, 0, "숨긴 행").Height(5, 15, hide: true)
            .Number(6, 0, 0.5, XlsBuilder.Time).Number(6, 1, 3.5).Text(6, 2, "오른쪽 위", XlsBuilder.RightTop).Height(6, 30)
            .Width(0, 14).Width(1, 12).Width(2, 12).Width(3, 12).Width(4, 20, hide: true);
        xls.Sheet("비밀", hidden: true).Text(0, 0, "보이면 안 됨");
        var memo = xls.Sheet("메모").Text(0, 0, "첫 줄\n둘째 줄").Number(1, 0, 42);
        for (var i = 0; i < filler; i++)
            memo.Number(2 + i, 0, i * 1.5);
        return xls.Save(Path.Combine(folder, "매출보고.xls"));
    }

    // ───────────────────────── XLS ─────────────────────────

    [Fact]
    public void Xls_values_formats_and_layout_are_read_like_excel_shows_them()
    {
        var book = XlsReader.Read(SalesXls(fx.NewFolder()));

        Assert.Equal(["매출", "메모"], book.Sheets.Select(s => s.Name)); // the hidden sheet is left out
        var sales = book.Sheets[0];
        var won = sales.Get(2, 1)!;
        Assert.Equal(("1,350,000원", true, 1350000.0, "#,##0\"원\""), (won.Text, won.IsNumber, won.Value, won.NumberFormat));
        var date = sales.Get(2, 2)!;
        Assert.Equal(("2026-10-01", October1, "yyyy-mm-dd"), (date.Text, date.Value, date.NumberFormat));
        Assert.Equal(("12.8%", "0.0%"), (sales.Get(2, 3)!.Text, sales.Get(2, 3)!.NumberFormat));
        Assert.Equal("2,220,000원", sales.Get(4, 1)!.Text);
        Assert.Equal(("TRUE", true, 1.0), (sales.Get(4, 2)!.Text, sales.Get(4, 2)!.IsBoolean, sales.Get(4, 2)!.Value));
        Assert.Equal(("#DIV/0!", false), (sales.Get(4, 3)!.Text, sales.Get(4, 3)!.IsNumber));
        var time = sales.Get(6, 0)!;
        Assert.Equal(("12:00", 0.5, "h:mm"), (time.Text, time.Value, time.NumberFormat));
        Assert.Equal(("3.5", null), (sales.Get(6, 1)!.Text, sales.Get(6, 1)!.NumberFormat)); // General

        Assert.Equal(CellAlign.Center, sales.Get(0, 0)!.Style.Align);
        Assert.Equal((CellAlign.Right, CellVerticalAlign.Top), (sales.Get(6, 2)!.Style.Align, sales.Get(6, 2)!.Style.VerticalAlign));
        Assert.Equal(new CellRange(0, 0, 0, 3), Assert.Single(sales.Merges));
        Assert.Equal([14.0, 12.0, 12.0, 12.0], Enumerable.Range(0, 4).Select(sales.ColumnWidth));
        Assert.Equal([4], sales.HiddenColumns);
        Assert.Equal([5], sales.HiddenRows);
        Assert.Equal(30, Assert.Single(sales.RowHeights).Value); // only the row that differs from the usual height

        var memo = book.Sheets[1];
        Assert.Equal("첫 줄\n둘째 줄", memo.Get(0, 0)!.Text);
        Assert.Equal("42", memo.Get(1, 0)!.Text);
    }

    [Fact]
    public async Task Password_protected_xls_fails_with_a_clear_message()
    {
        var xls = new XlsBuilder();
        xls.Sheet("Sheet1").Text(0, 0, "secret");
        var path = xls.Save(Path.Combine(fx.NewFolder(), "잠금.xls"), encrypted: true);

        Assert.Contains("password", Assert.Throws<InvalidDataException>(() => XlsReader.Read(path)).Message);
        var job = await fx.ConvertAsync([path], new Preset { TargetFormat = "xlsx" });
        Assert.Equal(JobState.Failed, job.State);
        Assert.Contains("password", Assert.Single(job.Files).ErrorDetail);
    }

    [Fact]
    public void Xlsx_saved_with_an_xls_name_is_read_as_xlsx()
    {
        var dir = fx.NewFolder();
        var xls = Path.Combine(dir, "웹에서 받은 파일.xls");
        File.Copy(OfficeTests.SalesWorkbook(dir), xls);

        var sales = XlsReader.Read(xls).Sheets[0];

        Assert.Equal("1,350,000원", sales.Get(2, 1)!.Text);
        Assert.Equal("#1F4E79", sales.Get(1, 0)!.Style.Fill); // what the XLSX reader keeps and ExcelDataReader doesn't
    }

    [Fact]
    public async Task Xls_to_xlsx_keeps_numbers_dates_and_their_formats()
    {
        var dir = fx.NewFolder();
        var xls = SalesXls(dir, filler: 400);
        Assert.True(new FileInfo(xls).Length > 8192);
        var source = XlsReader.Read(xls);

        var xlsx = Assert.Single(await ConvertAsync(xls, "xlsx"));

        using (var zip = ZipFile.OpenRead(xlsx))
        {
            XElement Part(string name)
            {
                using var stream = zip.GetEntry(name)!.Open();
                return XElement.Load(stream);
            }
            Assert.Equal(["매출", "메모"], Part("xl/workbook.xml").Descendants(S + "sheet").Select(s => (string)s.Attribute("name")!));
            var cells = Part("xl/worksheets/sheet1.xml").Descendants(S + "c").ToDictionary(c => (string)c.Attribute("r")!);
            var styles = Part("xl/styles.xml");
            var xfs = styles.Element(S + "cellXfs")!.Elements(S + "xf").ToList();
            string FormatCode(string reference)
            {
                var id = (int)xfs[(int)cells[reference].Attribute("s")!].Attribute("numFmtId")!;
                return (string)styles.Descendants(S + "numFmt").Single(f => (int)f.Attribute("numFmtId")! == id).Attribute("formatCode")!;
            }
            // Real numbers with their formats, not text: Excel can calculate with them.
            Assert.Null(cells["B3"].Attribute("t"));
            Assert.Equal("1350000", (string)cells["B3"].Element(S + "v")!);
            Assert.Equal("#,##0\"원\"", FormatCode("B3"));
            Assert.Equal(("46296", "yyyy-mm-dd"), ((string)cells["C3"].Element(S + "v")!, FormatCode("C3")));
            Assert.Equal("b", (string?)cells["C5"].Attribute("t"));
        }

        var result = XlsxReader.Read(xlsx);
        AssertSameCells(source, result);
        Assert.Equal(source.Sheets[0].Merges, result.Sheets[0].Merges);
        Assert.Equal(source.Sheets[0].HiddenRows, result.Sheets[0].HiddenRows);
        Assert.Equal(14, result.Sheets[0].ColumnWidth(0));
    }

    private static void AssertSameCells(Workbook expected, Workbook actual)
    {
        Assert.Equal(expected.Sheets.Select(s => s.Name), actual.Sheets.Select(s => s.Name));
        foreach (var (want, got) in expected.Sheets.Zip(actual.Sheets))
        {
            foreach (var (row, cells) in want.Rows)
            {
                foreach (var (column, cell) in cells)
                {
                    var other = got.Get(row, column);
                    Assert.True(other is not null, $"{want.Name} R{row + 1}C{column + 1} is missing");
                    Assert.Equal((cell.Text, cell.IsNumber, cell.Value, cell.NumberFormat, cell.IsBoolean),
                        (other.Text, other.IsNumber, other.Value, other.NumberFormat, other.IsBoolean));
                }
            }
        }
    }

    // ───────────────────────── PDF ─────────────────────────

    [Fact]
    public async Task Xls_to_pdf_without_libreoffice()
    {
        Assert.SkipUnless(fx.Converters.Any(c => c.Id == "rhwp" && fx.Catalog.StatusOf(c).IsAvailable), "rhwp not found");

        var pdf = Assert.Single(await ConvertAsync(SalesXls(fx.NewFolder()), "pdf"));

        // PDFium (for counting pages) is only known to the platform analyzer on desktop and mobile systems.
        if (OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() || OperatingSystem.IsLinux())
            Assert.True(PDFtoImage.Conversion.GetPageCount(await File.ReadAllBytesAsync(pdf, TestContext.Current.CancellationToken)) > 0);
    }

    // ───────────────────────── Routes ─────────────────────────

    [Theory]
    [InlineData("xls", "xlsx", "spreadsheet")]
    [InlineData("xls", "pdf", "rhwp")]
    public void Spreadsheets_convert_without_libreoffice(string from, string to, string engines)
    {
        Assert.Equal(engines.Split(','), BuiltInPlanner("rhwp").Plan(from, to)!.Steps.Select(s => s.Converter.Id));
        // Built-in conversions win even when LibreOffice is installed.
        Assert.DoesNotContain(fx.Catalog.CreatePlanner(["libreoffice", "rhwp"]).Plan(from, to)!.Steps, s => s.Converter.Id == "libreoffice");
    }

    [Fact]
    public void Spreadsheet_engine_has_no_same_format_edges()
    {
        var engine = fx.Converters.OfType<SpreadsheetConverter>().Single();
        Assert.DoesNotContain(engine.Edges, e => e.From == e.To);
        Assert.DoesNotContain(engine.Edges, e => e.To == "xls"); // XLS is read only; writing it needs LibreOffice
    }
}
