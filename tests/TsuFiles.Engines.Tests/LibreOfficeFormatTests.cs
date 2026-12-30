// The LibreOffice engine: which conversions it offers, and the --convert-to filter of each, which must match the
// application that opens the source.

using TsuFiles.Core.Conversion;
using TsuFiles.Core.Formats;
using TsuFiles.Engines.Office;

namespace TsuFiles.Engines.Tests;

public class LibreOfficeFormatTests(EngineFixture fx) : IClassFixture<EngineFixture>
{
    private IConverter LibreOffice => fx.Converters.Single(c => c.Id == "libreoffice");

    [Theory]
    [InlineData("docx", "pdf", "pdf:writer_pdf_Export")]
    [InlineData("doc", "pdf", "pdf:writer_pdf_Export")]
    [InlineData("doc", "docx", "docx:MS Word 2007 XML")]
    [InlineData("xlsx", "pdf", "pdf:calc_pdf_Export")]
    [InlineData("xls", "pdf", "pdf:calc_pdf_Export")]
    [InlineData("xls", "xlsx", "xlsx:Calc MS Excel 2007 XML")]
    public void Filters_follow_the_application_that_opens_the_file(string from, string to, string expected) =>
        Assert.Equal(expected, LibreOfficeConverter.FilterFor(from, to, pdfA: false));

    [Fact]
    public void It_converts_word_and_excel_files_only()
    {
        Assert.Equal(
            ["doc>docx", "doc>pdf", "docx>pdf", "xls>pdf", "xls>xlsx", "xlsx>pdf"],
            LibreOffice.Edges.Select(e => $"{e.From}>{e.To}").Order(StringComparer.Ordinal));
        // Built-in engines stay first: LibreOffice's edges cost more than a normal direct conversion.
        Assert.All(LibreOffice.Edges, e => Assert.True(e.Cost >= 25));
        // Read-only formats are never targets.
        Assert.All(LibreOffice.Edges, e => Assert.True(FormatRegistry.Get(e.To).Writable, e.To));
    }
}
