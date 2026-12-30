// Settings → Engines → "When LibreOffice is installed": Word and Excel files go to PDF through LibreOffice only when
// chosen, and always when their text needs shaping.

using TsuFiles.Core.Conversion;
using TsuFiles.Core.Settings;
using TsuFiles.Engines.Office;

namespace TsuFiles.Engines.Tests;

public class LibreOfficeRouteTests(EngineFixture fx) : IClassFixture<EngineFixture>
{
    /// <summary>The built-in engines with a LibreOffice that is installed, whatever this PC has.</summary>
    private RoutePlanner Planner(bool documents = false, bool sheets = false)
    {
        var libreOffice = new InstalledLibreOffice(LibreOfficeConverter.BuildEdges(documents, sheets));
        var converters = fx.Converters.Where(c => c.Id != "libreoffice").Append(libreOffice).ToList();
        var priority = new AppSettings().EnginePriority;
        return new RoutePlanner(converters, c => Math.Min(priority.IndexOf(c.Id) is >= 0 and var i ? i : priority.Count, 9));
    }

    [Theory]
    [InlineData("docx")]
    [InlineData("xlsx")]
    public void Word_and_excel_go_the_built_in_way_unless_libreoffice_is_chosen(string from)
    {
        // Issue #66 (Chinese punctuation in DOCX) and #67 (Excel print setup): a choice in Settings → Engines.
        Assert.Equal(["rhwp"], Planner().Plan(from, "pdf")!.Steps.Select(s => s.Converter.Id));

        var chosen = from == "docx" ? Planner(documents: true) : Planner(sheets: true);
        Assert.Equal("libreoffice", Assert.Single(chosen.Plan(from, "pdf")!.Steps).Converter.Id);
    }

    [Theory]
    [InlineData("docx")]
    [InlineData("xlsx")]
    public void Text_that_needs_shaping_goes_to_libreoffice_whatever_is_chosen(string from)
    {
        // Issues #185 and #202: rhwp draws Gujarati and Arabic unshaped, so such a document never takes a route through it.
        var route = Planner().Plan(from, "pdf", shaping: true);

        Assert.NotNull(route);
        Assert.DoesNotContain(route.Steps, s => s.Converter.Id == "rhwp");
        Assert.Contains(route.Steps, s => s.Converter.Id == "libreoffice");
    }

    [Theory]
    [InlineData("doc", "docx")]
    [InlineData("xls", "xlsx")]
    public void An_old_office_file_is_never_rebuilt_from_its_pdf(string from, string to)
    {
        // Through PDF the document would come back without its styles, fields, comments and formulas.
        foreach (var (documents, sheets) in new[] { (false, false), (true, false), (false, true), (true, true) })
            Assert.Equal(to, Assert.Single(Planner(documents, sheets).Plan(from, to)!.Steps).To);
    }

    [Fact]
    public void Each_choice_moves_only_its_own_formats()
    {
        var documents = Planner(documents: true);
        Assert.Equal(["rhwp"], documents.Plan("xlsx", "pdf")!.Steps.Select(s => s.Converter.Id));

        var sheets = Planner(sheets: true);
        Assert.Equal(["rhwp"], sheets.Plan("docx", "pdf")!.Steps.Select(s => s.Converter.Id));
    }

    private sealed class InstalledLibreOffice(IReadOnlyList<ConversionEdge> edges) : IConverter
    {
        public string Id => "libreoffice";
        public string DisplayName => "LibreOffice";
        public IReadOnlyList<ConversionEdge> Edges => edges;
        public int MaxParallelism => 1;
        public EngineStatus GetStatus() => EngineStatus.Available("test");

        public Task<IReadOnlyList<string>> ConvertAsync(ConversionStep step, IProgress<double>? progress, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
