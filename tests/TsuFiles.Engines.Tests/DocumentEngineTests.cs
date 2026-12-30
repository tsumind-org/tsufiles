// Tests for engines that are downloaded or bundled separately (LibreOffice, rhwp).
// They skip automatically when the engine is not available, so CI stays green without them.

using System.IO.Compression;
using TsuFiles.Core.Conversion;
using TsuFiles.Core.Presets;
using TsuFiles.Engines.Hwp;
using TsuFiles.Engines.Hwp.Hwpx;
using TsuFiles.Engines.Office;

namespace TsuFiles.Engines.Tests;

public class DocumentEngineTests(EngineFixture fx) : IClassFixture<EngineFixture>
{
    /// <summary>The engine with this id; skips the test when it is not registered.</summary>
    private IConverter Engine(string id)
    {
        var engine = fx.Converters.SingleOrDefault(c => c.Id == id);
        Assert.SkipUnless(engine is not null, $"{id} not registered");
        return engine!;
    }

    private void SkipUnlessAvailable(string id)
    {
        var status = fx.Catalog.StatusOf(Engine(id));
        Assert.SkipUnless(status.IsAvailable, $"{id} not available ({status.ReasonKey})");
    }

    /// <summary>The order breaks ties between routes: moving a line in EngineRegistry changes which engine converts a file.</summary>
    [Fact]
    public void Engines_are_registered_in_the_order_that_breaks_ties() =>
        Assert.Equal(["pdfsharp", "rhwp", "spreadsheet", "docx-writer", "libreoffice", "pdf-tables", "tesseract", "msoffice"],
            fx.Converters.Select(c => c.Id));

    [Theory]
    [InlineData("docx", "pdf", "pdf:writer_pdf_Export")]
    [InlineData("xlsx", "pdf", "pdf:calc_pdf_Export")]
    [InlineData("doc", "docx", "docx:MS Word 2007 XML")]
    public void LibreOffice_filter_names(string from, string to, string expected) =>
        Assert.Equal(expected, LibreOfficeConverter.FilterFor(from, to));

    [Fact]
    public async Task Word_to_pdf()
    {
        Assert.SkipUnless(fx.Converters.Any(c => c.Id is "rhwp" or "libreoffice" && fx.Catalog.StatusOf(c).IsAvailable), "no PDF renderer");
        var docx = EngineFixture.MakeDocx(fx.NewFolder(), "sample.docx", "TsuFiles 한글 문서 테스트", "두 번째 문단입니다. 文件转换 Hello");

        var job = await fx.ConvertAsync([docx], new Preset { TargetFormat = "pdf" });

        Assert.True(job.State == JobState.Completed, string.Join("; ", job.Files.Select(f => $"{f.ErrorKey} {f.ErrorDetail}")));
        Assert.True(new FileInfo(job.Outputs.Single()).Length > 1000);
    }

    [Fact]
    public async Task Rhwp_time_limit_grows_with_the_documents_text()
    {
        var dir = fx.NewFolder();
        var hwpx = await fx.MakeHwpxAsync(dir);
        using (var zip = ZipFile.OpenRead(hwpx))
            Assert.Equal(zip.Entries.Where(e => e.FullName.StartsWith("Contents/section", StringComparison.Ordinal)).Sum(e => e.Length), RhwpConverter.TextSize(hwpx));
        var hwp = Path.Combine(dir, "deflated.hwp");
        await File.WriteAllBytesAsync(hwp, new byte[1000], TestContext.Current.CancellationToken);
        Assert.Equal(3000, RhwpConverter.TextSize(hwp)); // not a ZIP: an HWP's text is deflated to about a third

        Assert.Equal(TimeSpan.FromMinutes(2), RhwpConverter.TimeLimit(0));
        Assert.Equal(TimeSpan.FromMinutes(32), RhwpConverter.TimeLimit(1024 * 1024));
        Assert.Equal(TimeSpan.FromMinutes(60), RhwpConverter.TimeLimit(100 * 1024 * 1024)); // a hung rhwp is still stopped
    }

    [Fact]
    public void A_direct_pdf_without_some_of_the_characters_is_noticed()
    {
        // Issue #993: rhwp's direct backend left out the Chinese characters its font lacked.
        var pdf = new GlyphPdfBuilder().Run("工费", 72, 72, 24).Glyph(" ", 96, 72, 6).Run("序号", 102, 72, 24).Save(Path.Combine(fx.NewFolder(), "direct.pdf"));

        Assert.False(RhwpConverter.DropsCharacters(pdf, 4));
        Assert.False(RhwpConverter.DropsCharacters(pdf, 3));
        Assert.True(RhwpConverter.DropsCharacters(pdf, 5));
        Assert.False(RhwpConverter.DropsCharacters(pdf, null)); // an HWP's characters aren't counted
        Assert.False(RhwpConverter.DropsCharacters(pdf, 1_000_000)); // too many to wait for the other backend
        var broken = Path.Combine(fx.NewFolder(), "broken.pdf");
        File.WriteAllText(broken, "not a pdf");
        Assert.False(RhwpConverter.DropsCharacters(broken, 5));
    }

    [Fact]
    public async Task Rhwp_progress_follows_the_characters_it_draws()
    {
        // A table cell takes hundreds of bytes of XML for a few characters, and rhwp's time goes by characters: a
        // 65-page workbook (12.8 MB of XML, 180 000 characters) was estimated at over three hours.
        var dir = fx.NewFolder();
        var xlsx = new XlsxBuilder();
        xlsx.Sheet("명단",
            XlsxBuilder.Row(1, xlsx.Text("A1", "이름"), xlsx.Text("B1", "금액")) +
            XlsxBuilder.Row(2, xlsx.Text("A2", "홍길동"), xlsx.Text("B2", "1,000")) +
            XlsxBuilder.Row(3, xlsx.Text("A3", "Kim Lee"), xlsx.Text("B3", "  7 ")));
        var hwpx = await fx.WriteHwpxAsync(xlsx.Save(Path.Combine(dir, "명단.xlsx")));

        Assert.Equal(2 + 2 + 3 + 5 + 6 + 1, RhwpConverter.Characters(hwpx)); // spaces aren't drawn
        var hwp = Path.Combine(dir, "deflated.hwp");
        await File.WriteAllBytesAsync(hwp, new byte[1000], TestContext.Current.CancellationToken);
        Assert.Null(RhwpConverter.Characters(hwp));

        Assert.Equal(TimeSpan.FromMinutes(10.5), RhwpConverter.Typical(180_000, 12 * 1048576, direct: false));
        Assert.Equal(TimeSpan.FromSeconds(36), RhwpConverter.Typical(180_000, 12 * 1048576, direct: true));
        Assert.Equal(TimeSpan.FromMinutes(15), RhwpConverter.Typical(null, 1048576, direct: false)); // an HWP: by its size
        Assert.Equal(TimeSpan.FromSeconds(1.5), RhwpConverter.Typical(10, 1000, direct: false));
    }

    [Theory]
    [InlineData("매출.xlsx", true)]
    [InlineData("old.XLS", true)]
    [InlineData("report.docx", false)]
    public void Rhwp_draws_documents_written_from_spreadsheets_with_its_direct_backend(string source, bool direct)
    {
        Assert.Equal(direct, RhwpConverter.UsesDirectBackend(source));
        Assert.All(SheetDocument.SourceFormats, f => Assert.Contains(f, DocumentReaders.BuiltInFormats));
    }

    [Fact]
    public async Task A_long_sheet_to_pdf_with_rhwp()
    {
        SkipUnlessAvailable("rhwp");
        var dir = fx.NewFolder();
        var xlsx = new XlsxBuilder();
        xlsx.Sheet("재고", XlsxBuilder.Row(1, xlsx.Text("A1", "품명"), xlsx.Text("B1", "수량"), xlsx.Text("C1", "단가")) +
            string.Concat(Enumerable.Range(1, 120).Select(i =>
                XlsxBuilder.Row(i + 1, xlsx.Text($"A{i + 1}", $"부품 {i}"), XlsxBuilder.Number($"B{i + 1}", i), XlsxBuilder.Number($"C{i + 1}", i * 1000)))));
        var path = xlsx.Save(Path.Combine(dir, "재고.xlsx"));
        Assert.Equal(["rhwp"], fx.Catalog.CreatePlanner(["rhwp"]).Plan("xlsx", "pdf")!.Steps.Select(s => s.Converter.Id));

        var job = await fx.ConvertAsync([path], new Preset { TargetFormat = "pdf" });

        Assert.True(job.State == JobState.Completed, string.Join("; ", job.Files.Select(f => $"{f.ErrorKey} {f.ErrorDetail}")));
        if (OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() || OperatingSystem.IsLinux())
            Assert.True(PDFtoImage.Conversion.GetPageCount(await File.ReadAllBytesAsync(job.Outputs.Single(), TestContext.Current.CancellationToken)) >= 2);
    }
}
