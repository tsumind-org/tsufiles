// TsuFiles: mục tiêu fuzz đợt cuối Phase NN1-B (docs/THREAT_MODEL.md mục 4): bố cục XLS (XlsLayout),
// dữ liệu kéo thả từ trình duyệt (BrowserDragFormats). Gói Setup (SetupPayload) ở tests/TsuFiles.Setup.Tests.
// Tệp gốc dựng bằng các bộ dựng có sẵn (SpreadsheetBuilders.cs) - không cần tệp mẫu.

using System.Text;
using TsuFiles.Core.Web;
using TsuFiles.Engines.Office.Sheets;

namespace TsuFiles.Engines.Tests;

public sealed partial class ForkFuzzTests
{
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
