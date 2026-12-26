// "Metadata": settings schema 72 brings the tool to existing libraries (in the palette only, after Add background), the
// conversion it starts carries the edits and writes them through the one engine that writes only metadata (never a
// re-encode), a route without it is refused, edits are read leniently, History offers no Retry an older TsuFiles would run
// without the edits, and "Replace the original" is the tool's own output rule.

using System.Text.Json;
using System.Text.Json.Nodes;
using TsuFiles.Core.Conversion;
using TsuFiles.Core.History;
using TsuFiles.Core.Presets;
using TsuFiles.Core.Settings;

namespace TsuFiles.Core.Tests;

public class MetadataToolTests
{
    private static Preset Tool() => BuiltInData.CreatePresets().Single(p => p.Id == BuiltInData.MetadataId);

    private static MetadataEdits Edits() => new()
    {
        Set = { ["XMP-dc:Title"] = ["Harbour"], ["XMP-dc:Creator"] = ["Smith, John", "Kim"] },
        Remove = ["GPS:GPSLatitude"],
        RemoveLocation = true,
    };

    private static UserDataStore Saved(TempDir dir)
    {
        var store = new UserDataStore(dir.Path);
        store.Load();
        store.SaveSettings();
        store.SaveLibrary();
        return store;
    }

    [Theory]
    [InlineData("XMP-dc:Title", true)]
    [InlineData("IPTC:Caption-Abstract", true)]
    [InlineData("XMP-iptcCore:CreatorWorkEmail", true)]
    [InlineData("Title", false)]                          // no group: ExifTool would write it wherever it likes
    [InlineData("XMP-dc:Title=x", false)]
    [InlineData("-all", false)]
    [InlineData("XMP-dc:Title\n-o", false)]
    [InlineData("XMP-dc:Title ", false)]
    [InlineData("XMP-dc:GPS*", false)]
    [InlineData("a:b:c", false)]
    [InlineData("", false)]
    public void Only_one_named_field_is_a_field(string key, bool accepted) =>
        Assert.Equal(accepted, MetadataEdits.IsFieldKey(key));

    [Fact]
    public void The_edits_are_written_only_by_an_engine_that_writes_only_metadata_and_refused_without_one()
    {
        var plain = new FakeEngine("plain", [new ConversionEdge("jpg", "jpg"), new ConversionEdge("mp4", "mp4")]);
        var exifTool = new FakeEngine("exiftool", [new ConversionEdge("jpg", "jpg", Metadata: true)]);
        var planner = new RoutePlanner([plain, exifTool]);

        // An ordinary conversion never takes the metadata edge, and one with edits takes nothing else.
        Assert.Same(plain, planner.Plan("jpg", "jpg")!.Steps.Single().Converter);
        var route = planner.Plan("jpg", "jpg", metadata: true)!;
        Assert.Equal((exifTool, true), (route.Steps.Single().Converter, route.Steps.Single().Metadata));
        Assert.Null(planner.Plan("mp4", "mp4", metadata: true));
        Assert.Null(planner.Plan("jpg", "png", metadata: true));
        Assert.True(planner.CanConvert("jpg", "jpg", metadata: true));
        Assert.False(planner.CanConvert("mp4", "mp4", metadata: true));
        // Never a step of a longer route either.
        Assert.Null(new RoutePlanner([exifTool, new FakeEngine("png", [new ConversionEdge("jpg", "png")])]).Plan("jpg", "png", metadata: true));
        Assert.Same(plain, new RoutePlanner([exifTool, plain]).Plan("jpg", "jpg")!.Steps.Single().Converter);
    }

    private sealed class FakeEngine(string id, IReadOnlyList<ConversionEdge> edges) : IConverter
    {
        public int Runs { get; private set; }
        public string Id => id;
        public string DisplayName => id;
        public IReadOnlyList<ConversionEdge> Edges => edges;
        public int MaxParallelism => 1;
        public EngineStatus GetStatus() => EngineStatus.Available();

        public Task<IReadOnlyList<string>> ConvertAsync(ConversionStep step, IProgress<double>? progress, CancellationToken cancellationToken)
        {
            Runs++;
            var output = step.Output.Allocate(step.To)!;
            File.Copy(step.InputPath, output);
            return Task.FromResult<IReadOnlyList<string>>([output]);
        }
    }
}
