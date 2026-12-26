using Avalonia.Headless.XUnit;
using TsuFiles.App.Services;
using TsuFiles.Core.Conversion;
using TsuFiles.Core.Formats;
using TsuFiles.Core.Localization;
using TsuFiles.Core.Presets;
using TsuFiles.Engines.Infrastructure;

namespace TsuFiles.App.Tests;

/// <summary>Which slices of a donut run on the dropped files, and the reason the others give.</summary>
[Collection("MainWindow")]
public class PresetAvailabilityTests
{
    private sealed class FakeConverter(string id, params ConversionEdge[] edges) : IConverter
    {
        public string Id => id;
        public string DisplayName => id;
        public IReadOnlyList<ConversionEdge> Edges => edges;
        public int MaxParallelism => 1;
        public bool Available { get; init; } = true;
        public int StatusCalls { get; private set; }

        public EngineStatus GetStatus()
        {
            StatusCalls++;
            return Available ? EngineStatus.Available() : EngineStatus.Unavailable("engine.reason.not_found");
        }

        public Task<IReadOnlyList<string>> ConvertAsync(ConversionStep step, IProgress<double>? progress, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private static Preset BuiltIn(string id) => BuiltInData.CreatePresets().Single(p => p.Id == id);

    private static FileFormat Format(string id) => FormatRegistry.Get(id);

    private static EnginePackageState Package(string name, ILocalizer loc, params string[] converters) =>
        new(new EnginePackage(name, [], 0, converters), loc) { Status = EnginePackageStatus.NotInstalled };

    [AvaloniaFact]
    public void A_slice_says_which_package_it_needs_or_that_nothing_converts()
    {
        TestServices.EnsureInitialized("vi");
        var loc = AppHost.Get<ILocalizer>();
        var catalog = new ConverterCatalog([
            new FakeConverter("pdfsharp", new ConversionEdge("jpg", "pdf")),
            new FakeConverter("docx-writer", new ConversionEdge("pdf", "docx")),
            new FakeConverter("tesseract", new ConversionEdge("jpg", "pdf", Ocr: true)) { Available = false },
        ]);
        var tesseract = Package("tesseract", loc, "tesseract");
        var availability = new PresetAvailability(catalog, loc, [tesseract]);

        Assert.Null(availability.Check(BuiltIn("to-pdf"), [Format("jpg")]));
        Assert.Null(availability.Check(BuiltIn("to-docx"), [Format("pdf")]));
        // A picture goes to Word through the recognition of its text, never as a picture in a Word file.
        Assert.Equal(loc.Format("engine.reason.needs_package", tesseract.Name), availability.Check(BuiltIn("to-docx"), [Format("jpg")]));
        Assert.Equal(loc["error.no_route"], availability.Check(BuiltIn("to-xlsx"), [Format("docx")]));
        // One convertible file among several is enough; the others fail with their reason.
        Assert.Null(availability.Check(BuiltIn("to-pdf"), [Format("docx"), Format("jpg")]));
    }

    [AvaloniaFact]
    public void A_pdf_merges_as_it_is_and_folders_or_unknown_files_never_convert()
    {
        TestServices.EnsureInitialized("vi");
        var loc = AppHost.Get<ILocalizer>();
        var converter = new FakeConverter("pdfsharp", new ConversionEdge("jpg", "pdf"));
        var availability = new PresetAvailability(new ConverterCatalog([converter]), loc, []);

        Assert.Null(availability.Check(BuiltIn("merge-pdf"), [Format("pdf")]));
        var calls = converter.StatusCalls;
        Assert.Equal(loc["error.unsupported_source"], availability.Check(BuiltIn("to-pdf"), []));
        Assert.Equal(loc["error.no_route"], availability.Check(BuiltIn("to-pdf"), [Format(FormatRegistry.Folder)]));
        Assert.Equal(calls, converter.StatusCalls); // answered without planning a route
    }

    /// <summary>With every engine installed, no donut offers a slice that can't run: the formats of ADR-0014, slice by slice.</summary>
    [AvaloniaTheory]
    [InlineData("pdf", "pdf")]
    [InlineData("office", "docx", "doc")]
    [InlineData("spreadsheets", "xlsx", "xls")]
    [InlineData("images", "jpg", "png", "tiff", "bmp", "webp", "heic", "gif")]
    public void Every_slice_runs_on_the_files_of_its_donut(string donut, params string[] formats)
    {
        TestServices.EnsureInitialized("vi");
        var loc = AppHost.Get<ILocalizer>();
        var catalog = AppHost.Get<ConverterCatalog>();
        var all = catalog.All.Select(c => c.Id).ToArray();
        var availability = new PresetAvailability(catalog, loc, [Package("all", loc, all)], () => catalog.CreatePlanner(all));

        var dead = new List<string>();
        foreach (var id in BuiltInData.CreateProfiles().Single(p => p.Id == donut).PresetIds)
            foreach (var format in formats.Where(f => BuiltIn(id).TargetFormat != f || BuiltIn(id).Pdf is { Ocr: true } or { MergeIntoSingle: true }))
                if (availability.Check(BuiltIn(id), [Format(format)]) is { } reason)
                    dead.Add($"{format} → {id}: {reason}");

        // DOC and XLS to their new formats go through Office or LibreOffice, which tell their edges only where installed.
        if (!catalog.StatusOf(catalog.All.Single(c => c.Id == "libreoffice")).IsAvailable && !OperatingSystem.IsWindows())
            dead.RemoveAll(d => d.StartsWith("doc → to-docx", StringComparison.Ordinal) || d.StartsWith("xls → to-xlsx", StringComparison.Ordinal));
        Assert.Empty(dead);
    }
}
