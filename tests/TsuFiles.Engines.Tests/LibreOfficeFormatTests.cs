// Formats only LibreOffice reads (Works / WPS, WordPerfect, AbiWord, Apple iWork, StarOffice): the --convert-to filter of every edge must match the application that opens the source, and
// sample files (AbiWord, flat OpenDocument written in the test) convert when LibreOffice is installed.

using System.IO.Compression;
using System.Text;
using ImageMagick;
using TsuFiles.Core.Conversion;
using TsuFiles.Core.Presets;
using TsuFiles.Engines.Office;
using UglyToad.PdfPig;

namespace TsuFiles.Engines.Tests;

public class LibreOfficeFormatTests(EngineFixture fx) : IClassFixture<EngineFixture>
{
    private IConverter LibreOffice => fx.Converters.Single(c => c.Id == "libreoffice");

    private void SkipUnlessInstalled() =>
        Assert.SkipUnless(fx.Catalog.StatusOf(LibreOffice).IsAvailable, "LibreOffice not installed");

    [Theory]
    [InlineData("wpd", "pdf", "pdf:writer_pdf_Export")]
    [InlineData("pages", "docx", "docx:MS Word 2007 XML")]
    [InlineData("abw", "odt", "odt")]
    [InlineData("wps", "txt", "txt:Text (encoded):UTF8")]
    [InlineData("numbers", "xlsx", "xlsx:Calc MS Excel 2007 XML")]
    [InlineData("sdc", "csv", "csv:Text - txt - csv (StarCalc):44,34,76")]
    [InlineData("et", "pdf", "pdf:calc_pdf_Export")]
    [InlineData("key", "pptx", "pptx:Impress MS PowerPoint 2007 XML")]
    [InlineData("dps", "odp", "odp")]
    [InlineData("cwk", "docx", "docx:MS Word 2007 XML")]
    [InlineData("602", "pdf", "pdf:writer_pdf_Export")]
    [InlineData("psw", "odt", "odt")]
    [InlineData("fods", "xlsx", "xlsx:Calc MS Excel 2007 XML")]
    [InlineData("fodp", "pdf", "pdf:impress_pdf_Export")]
    [InlineData("docx", "fodt", "fodt:OpenDocument Text Flat XML")]
    [InlineData("odt", "ott", "ott:writer8_template")]
    [InlineData("ods", "ots", "ots:calc8_template")]
    [InlineData("xlsx", "xlt", "xlt:MS Excel 97 Vorlage/Template")]
    [InlineData("pptx", "otp", "otp:impress8_template")]
    public void Filters_follow_the_application_that_opens_the_file(string from, string to, string expected) =>
        Assert.Equal(expected, LibreOfficeConverter.FilterFor(from, to, pdfA: false));

    [Fact]
    public void Every_edge_has_a_filter_of_its_application()
    {
        string[] impress = ["pptx", "ppt", "odp", "otp", "fodp", "key", "dps"];
        string[] calc = ["xlsx", "xls", "xlt", "ods", "ots", "fods", "csv", "et", "numbers", "sdc"];
        foreach (var edge in LibreOffice.Edges)
        {
            var filter = LibreOfficeConverter.FilterFor(edge.From, edge.To, pdfA: false);
            var application = impress.Contains(edge.From) ? "impress" : calc.Contains(edge.From) ? "calc" : "writer";
            if (edge.To is "pdf")
                Assert.Equal($"{edge.To}:{application}_{edge.To}_Export", filter);
            else if (edge.To is not ("odt" or "ods" or "odp"))
                Assert.Contains(':', filter);
        }
        // Built-in engines stay first: LibreOffice's edges cost more than a normal direct conversion, except
        // presentations → PDF, which it lays out like PowerPoint (Settings → Engines, on by default).
        Assert.All(LibreOffice.Edges.Where(e => !(impress.Contains(e.From) && e.To == "pdf")), e => Assert.True(e.Cost >= 25));
        foreach (var from in new[] { "dot", "wps", "wpd", "lwp", "abw", "pages", "sdw", "cwk", "mcw", "602", "psw", "fodt", "ott", "et", "numbers", "sdc", "fods", "ots", "xlt", "key", "dps", "fodp", "otp" })
            Assert.Contains(LibreOffice.Edges, e => e.From == from && e.To == "pdf");
        // Read-only formats are never targets.
        Assert.All(LibreOffice.Edges, e => Assert.True(Core.Formats.FormatRegistry.Get(e.To).Writable, e.To));
    }

    [Fact]
    public async Task Flat_opendocument_and_text_formats_convert()
    {
        SkipUnlessInstalled();
        var folder = fx.NewFolder();
        async Task<string> Write(string name, string text)
        {
            var path = Path.Combine(folder, name);
            await File.WriteAllTextAsync(path, text, TestContext.Current.CancellationToken);
            return path;
        }
        const string Office = "xmlns:office=\"urn:oasis:names:tc:opendocument:xmlns:office:1.0\" xmlns:text=\"urn:oasis:names:tc:opendocument:xmlns:text:1.0\" " +
                              "xmlns:table=\"urn:oasis:names:tc:opendocument:xmlns:table:1.0\" xmlns:draw=\"urn:oasis:names:tc:opendocument:xmlns:drawing:1.0\" " +
                              "xmlns:svg=\"urn:oasis:names:tc:opendocument:xmlns:svg-compatible:1.0\" office:version=\"1.3\"";
        var fodt = await Write("letter.fodt", $"<?xml version=\"1.0\" encoding=\"UTF-8\"?><office:document {Office} office:mimetype=\"application/vnd.oasis.opendocument.text\"><office:body><office:text><text:p>Hello flat text</text:p></office:text></office:body></office:document>");
        var fods = await Write("sheet.fods", $"<?xml version=\"1.0\" encoding=\"UTF-8\"?><office:document {Office} office:mimetype=\"application/vnd.oasis.opendocument.spreadsheet\"><office:body><office:spreadsheet><table:table table:name=\"Data\"><table:table-row><table:table-cell office:value-type=\"string\"><text:p>Flat cell</text:p></table:table-cell><table:table-cell office:value-type=\"float\" office:value=\"42\"><text:p>42</text:p></table:table-cell></table:table-row></table:table></office:spreadsheet></office:body></office:document>");
        var fodp = await Write("deck.fodp", $"<?xml version=\"1.0\" encoding=\"UTF-8\"?><office:document {Office} office:mimetype=\"application/vnd.oasis.opendocument.presentation\"><office:body><office:presentation><draw:page draw:name=\"p1\"><draw:frame svg:x=\"2cm\" svg:y=\"2cm\" svg:width=\"20cm\" svg:height=\"3cm\"><draw:text-box><text:p>Flat slide</text:p></draw:text-box></draw:frame></draw:page></office:presentation></office:body></office:document>");
        // T602: plain text with dot commands, written by the Czech word processor.
        var t602 = await Write("memo.602", "@CT 0\n@LM 1\nHello T602 memo\n");

        Assert.Contains("Hello flat text", DocxText(await ConvertAsync(fodt, "docx")));
        using (var pdf = PdfDocument.Open(await ConvertAsync(t602, "pdf")))
            Assert.Contains("Hello T602 memo", pdf.GetPage(1).Text);
        using (var pdf = PdfDocument.Open(await ConvertAsync(fodp, "pdf")))
            Assert.Contains("Flat slide", pdf.GetPage(1).Text);

        // Templates and flat XML out: OpenDocument packages with the template media type.
        Assert.Equal("application/vnd.oasis.opendocument.text-template", Mimetype(await ConvertAsync(fodt, "ott")));
        Assert.Equal("application/vnd.oasis.opendocument.spreadsheet-template", Mimetype(await ConvertAsync(fods, "ots")));
        Assert.Equal("application/vnd.oasis.opendocument.presentation-template", Mimetype(await ConvertAsync(fodp, "otp")));
        var flat = await ConvertAsync(await ConvertAsync(fodt, "odt"), "fodt");
        Assert.Contains("Hello flat text", await File.ReadAllTextAsync(flat, TestContext.Current.CancellationToken));
        // An Excel 97 template, read back by the built-in spreadsheet engine.
        var xlt = await ConvertAsync(fods, "xlt");
        Assert.Equal("xlt", Core.Formats.FormatRegistry.Detect(xlt)!.Id);
        Assert.Contains("Flat cell,42", await File.ReadAllTextAsync(await ConvertAsync(xlt, "csv"), TestContext.Current.CancellationToken));
    }

    private static string DocxText(string docx) =>
        string.Concat(DocxAssert.Paragraphs(DocxAssert.ReadBack(docx).Sections.SelectMany(s => s.Blocks)).Select(DocxAssert.TextOf));

    private static string Mimetype(string package)
    {
        using var zip = ZipFile.OpenRead(package);
        return new StreamReader(zip.GetEntry("mimetype")!.Open()).ReadToEnd();
    }

    [Fact]
    public async Task AbiWord_to_pdf_and_docx()
    {
        SkipUnlessInstalled();
        var abw = Path.Combine(fx.NewFolder(), "note.abw");
        await File.WriteAllTextAsync(abw, """
            <?xml version="1.0" encoding="UTF-8"?>
            <!DOCTYPE abiword PUBLIC "-//ABISOURCE//DTD AWML 1.0 Strict//EN" "http://www.abisource.com/awml.dtd">
            <abiword template="false" xmlns="http://www.abisource.com/awml.dtd" version="3.0.4" fileformat="1.1">
            <section><p>Hello AbiWord</p><p>Second paragraph</p></section>
            </abiword>
            """, TestContext.Current.CancellationToken);

        var pdf = await ConvertAsync(abw, "pdf");
        using (var document = PdfDocument.Open(pdf))
            Assert.Contains("Hello AbiWord", string.Concat(document.GetPages().Select(p => p.Text)));
        var docx = await ConvertAsync(abw, "docx");
        Assert.Contains("Second paragraph", string.Concat(DocxAssert.Paragraphs(DocxAssert.ReadBack(docx).Sections.SelectMany(s => s.Blocks)).Select(DocxAssert.TextOf)));
    }

    private async Task<string> ConvertAsync(string input, string target)
    {
        var job = await fx.ConvertAsync([input], new Preset { TargetFormat = target });
        Assert.True(job.State == JobState.Completed, string.Join("; ", job.Files.Select(f => $"{f.ErrorKey} {f.ErrorDetail}")));
        return job.Outputs.Single();
    }
}
