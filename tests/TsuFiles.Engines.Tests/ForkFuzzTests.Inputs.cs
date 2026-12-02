// TsuFiles: mục tiêu fuzz đợt cuối Phase NN1-B (docs/THREAT_MODEL.md mục 4): Shapefile + DBF, bố cục XLS (XlsLayout),
// dữ liệu kéo thả từ trình duyệt (BrowserDragFormats). Gói Setup (SetupPayload) ở tests/TsuFiles.Setup.Tests.
// Tệp gốc dựng bằng các bộ dựng có sẵn (GeoBuilders.cs, SpreadsheetBuilders.cs) - không cần tệp mẫu.

using System.Text;
using TsuFiles.Core.Web;
using TsuFiles.Engines.Geo;
using TsuFiles.Engines.Office.Sheets;

namespace TsuFiles.Engines.Tests;

public sealed partial class ForkFuzzTests
{
    [Theory]
    [InlineData(3)]    // PolyLine
    [InlineData(5)]    // Polygon (vòng ngoài + lỗ)
    [InlineData(8)]    // MultiPoint
    [InlineData(11)]   // PointZ
    public void Shapefile_reader_survives_mutations(int shapeType)
    {
        (double X, double Y)[] outer = [(0, 0), (0, 10), (10, 10), (10, 0), (0, 0)];
        (double X, double Y)[] hole = [(2, 2), (4, 2), (4, 4), (2, 4), (2, 2)];
        var builder = new ShapefileBuilder(shapeType);
        _ = shapeType switch
        {
            3 => builder.Parts(3, [(0, 0), (5, 5), (10, 0)], [(1, 1), (2, 3)]),
            5 => builder.Parts(5, outer, hole).Parts(5, outer),
            8 => builder.MultiPoint((1, 2), (3, 4), (5, 6)),
            _ => builder.PointZ(106.7, 10.8, 12).PointZ(105.8, 21, 3),
        };
        builder.Null();
        var folder = Directory.CreateDirectory(Path.Combine(_folder, "seed-shp-" + shapeType)).FullName;
        var seed = File.ReadAllBytes(builder.Save(folder, "seed"));
        FuzzFile("shp", seed, path => ShapefileFormat.Read(path, CancellationToken.None));
    }

    [Fact]
    public void Dbf_reader_survives_mutations()
    {
        var path = Path.Combine(_folder, "seed.dbf");
        new DbfBuilder()
            .Field("TEN", 'C', 24).Field("DAN_SO", 'N', 10).Field("TY_LE", 'N', 8, 3).Field("NGAY", 'D', 8).Field("CO", 'L', 1)
            .Row("Hà Nội", "8435700", "0.125", "20261202", "T")
            .Row(true, "đã xoá", "1", "0", "19991231", "F")
            .Row("Huế", "", "", "", "?")
            .Save(path);
        FuzzFile("dbf", File.ReadAllBytes(path), p => DbfFormat.Read(p, null, 10_000, CancellationToken.None));
        FuzzFile("dbf-cpg", File.ReadAllBytes(path), p => DbfFormat.Read(p, "UTF-8", 10_000, CancellationToken.None));
    }

    [Theory]
    [InlineData(0)]     // < 4 KB: sổ nằm trong mini stream của tệp compound
    [InlineData(400)]   // lớn hơn: sector thường, chuỗi FAT dài hơn
    public void Xls_layout_survives_mutations_of_the_compound_file(int filler)
    {
        var seed = File.ReadAllBytes(SeedXls(filler));
        Fuzz("xls-" + filler, seed, data =>
        {
            if (XlsLayout.WorkbookStream(data) is { } workbook)
                _ = XlsLayout.Parse(workbook);
        });
    }

    [Fact]
    public void Xls_layout_survives_mutations_of_the_biff_records()
    {
        var workbook = XlsLayout.WorkbookStream(File.ReadAllBytes(SeedXls(0)));
        Assert.NotNull(workbook);
        Fuzz("biff", workbook, data => XlsLayout.Parse(data));
    }

    private string SeedXls(int filler)
    {
        var xls = new XlsBuilder();
        xls.Sheet("Doanh thu")
            .Text(0, 0, "Theo chi nhánh", XlsBuilder.Centered).Merge(0, 0, 0, 3)
            .Text(1, 0, "Hà Nội").Number(1, 1, 1350000, XlsBuilder.Won).Number(1, 2, 46000, XlsBuilder.Date).Number(1, 3, 0.1, XlsBuilder.Percent)
            .Text(2, 0, "hàng ẩn").Height(2, 15, hide: true)
            .Bool(3, 0, true).Error(3, 1, 0x07).Height(3, 30)
            .Width(0, 14).Width(1, 12).Width(4, 20, hide: true);
        xls.Sheet("Ẩn", hidden: true).Text(0, 0, "x");
        var memo = xls.Sheet("Ghi chú").Text(0, 0, "dòng một\ndòng hai");
        for (var i = 0; i < filler; i++)
            memo.Number(1 + i, 0, i * 1.5);
        return xls.Save(Path.Combine(_folder, $"seed-{filler}.xls"));
    }

    [Fact]
    public void File_group_descriptor_parser_survives_mutations()
    {
        var seed = BrowserDragFormats.BuildFileGroupDescriptor(
            [new FileDescriptor("báo cáo.pdf", 123_456, false), new FileDescriptor("thư mục", null, true), new FileDescriptor("a.png", 0, false)]);
        Fuzz("FileGroupDescriptorW", seed, data =>
        {
            foreach (var entry in BrowserDragFormats.ParseFileGroupDescriptor(data))
                _ = entry.Name.Length;
        });
    }

    /// <summary>Mọi định dạng văn bản kéo thả, mã hoá như trình duyệt ghi (UTF-16 LE có/không BOM, UTF-8).</summary>
    [Theory]
    [InlineData("utf16", "https://example.com/tai-lieu.pdf\nTài liệu\nhttps://example.com/b.png\nẢnh")]
    [InlineData("utf16", "# chú thích\r\nhttps://example.com/a\r\n\r\nhttps://example.com/b?x=1&y=2\r\n")]
    [InlineData("utf8", "application/pdf:bao-cao.pdf:https://example.com/files/bao-cao.pdf")]
    [InlineData("utf8bom", "[InternetShortcut]\r\nURL=https://example.com/trang\r\nIconIndex=0\r\n")]
    [InlineData("utf16bom", "Version:0.9\r\nStartHTML:0\r\n<html><body><!--StartFragment--><img alt='x' src=\"https://example.com/a.png?w=1&amp;h=2\"><!--EndFragment--></body></html>")]
    [InlineData("utf8", "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==")]
    [InlineData("utf8", "data:text/plain;charset=utf-8,Xin%20ch%C3%A0o%2C%20TsuFiles")]
    public void Browser_drag_text_parsers_survive_mutations(string encoding, string text)
    {
        byte[] seed = encoding switch
        {
            "utf16" => Encoding.Unicode.GetBytes(text + "\0\0"),
            "utf16bom" => [0xFF, 0xFE, .. Encoding.Unicode.GetBytes(text)],
            "utf8bom" => [0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes(text)],
            _ => Encoding.UTF8.GetBytes(text),
        };
        Fuzz("drag-" + encoding + "-" + text[..Math.Min(text.Length, 12)], seed, data =>
        {
            var decoded = BrowserDragFormats.DecodeText(data);
            _ = BrowserDragFormats.ParseMozUrl(decoded);
            _ = BrowserDragFormats.ParseUriList(decoded);
            _ = BrowserDragFormats.ParseDownloadUrl(decoded);
            _ = BrowserDragFormats.ParseInternetShortcut(decoded);
            _ = BrowserDragFormats.DecodeDataUrl(BrowserDragFormats.ImageOnly(decoded) ?? decoded, maxBytes: 1 << 20);
        });
    }
}
