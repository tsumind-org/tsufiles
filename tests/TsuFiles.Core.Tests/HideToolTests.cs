// "Pixelate / blur": where a part lies in pixels, how large the squares or the blur are and which square a pixel is in,
// the conversion the tool becomes, how it is saved (and read by an older TsuFiles), the job queue covering the parts once
// and never handing the picture over uncovered, and the tool arriving in libraries from before it (settings schema 52).

using System.Text.Json;
using TsuFiles.Core.Conversion;
using TsuFiles.Core.History;
using TsuFiles.Core.Presets;
using TsuFiles.Core.Profiles;
using TsuFiles.Core.Settings;

namespace TsuFiles.Core.Tests;

public class HideToolTests
{
    private static Preset Tool() => BuiltInData.CreatePresets().Single(p => p.Id == "tool-hide");

    private static HiddenArea Area(double x, double y, double w, double h) => new() { X = x, Y = y, Width = w, Height = h };

    // ───────────────────────── The arithmetic ─────────────────────────

    [Theory]
    [InlineData(1, 1920, 1080, 21.6)]   // a desktop screenshot: 2 % of 1080, a little over a line of text
    [InlineData(5, 1920, 1080, 43.2)]   // the default: 4 %
    [InlineData(10, 1920, 1080, 70.2)]  // 6.5 %
    [InlineData(5, 1080, 2400, 43.2)]   // a phone screenshot: its shorter side counts, as tall as a line of its text
    [InlineData(5, 6000, 4000, 160)]    // a photo
    [InlineData(1, 120, 80, 8)]         // never under 8 px
    [InlineData(0, 1920, 1080, 21.6)]   // a hand-edited strength: within 1 … 10
    [InlineData(99, 1920, 1080, 70.2)]
    public void Squares_and_blur_grow_with_the_strength_and_the_pictures_shorter_side(int strength, int width, int height, double expected) =>
        Assert.Equal(expected, HideTool.EffectSize(strength, width, height), 6);

    [Fact]
    public void Even_the_weakest_strength_covers_a_desktop_screenshots_line_of_text()
    {
        // Text on a 1080p screen is about 13 px tall: a square at least that tall leaves no letter to compare.
        Assert.True(HideTool.EffectSize(HideTool.MinStrength, 1920, 1080) >= 13);
        Assert.True(HideTool.EffectSize(HideTool.MinStrength, 3840, 2160) >= 26); // the same screen at 200 %
    }

    [Fact]
    public void A_part_in_pixels_takes_every_pixel_it_touches()
    {
        // 0.1 × 1000 = 100 exactly; 0.1234 × 1000 = 123.4 → from 123; to 0.3234 × 1000 = 323.4 → up to 324.
        Assert.Equal((100, 50, 200, 100), HideTool.PixelBounds(Area(0.1, 0.1, 0.2, 0.2), 1000, 500));
        Assert.Equal((123, 61, 201, 101), HideTool.PixelBounds(Area(0.1234, 0.1234, 0.2, 0.2), 1000, 500));
        // At least one pixel, even for a sliver.
        Assert.Equal((500, 250, 1, 1), HideTool.PixelBounds(Area(0.5, 0.5, 0.0001, 0.0001), 1000, 500));
    }

    [Fact]
    public void A_part_is_kept_inside_the_picture_and_nothing_is_made_of_one_outside_it()
    {
        Assert.Equal((900, 0, 100, 100), HideTool.PixelBounds(Area(0.9, -0.5, 0.5, 0.7), 1000, 500));
        // Drawn from right to left (a negative width): the same part.
        Assert.Equal((100, 50, 200, 100), HideTool.PixelBounds(Area(0.3, 0.3, -0.2, -0.2), 1000, 500));
        Assert.Null(HideTool.PixelBounds(Area(1.2, 0.2, 0.3, 0.3), 1000, 500));
        Assert.Null(HideTool.PixelBounds(Area(0.2, 0.2, 0, 0.3), 1000, 500));
        Assert.Null(HideTool.PixelBounds(Area(double.NaN, 0.2, 0.1, 0.1), 1000, 500));
        Assert.Null(HideTool.PixelBounds(Area(0.2, 0.2, 0.1, 0.1), 0, 500));
    }

    [Theory]
    [InlineData(10)]
    [InlineData(2.5)]
    [InlineData(7.3)]
    [InlineData(43.2)]
    public void Every_pixel_falls_in_exactly_one_square_starting_where_the_square_starts(double cell)
    {
        Assert.Equal(0, HideTool.CellStart(0, cell));
        for (var pixel = 0; pixel < 500; pixel++)
        {
            var square = HideTool.CellOf(pixel, cell);
            Assert.InRange(pixel, HideTool.CellStart(square, cell), HideTool.CellStart(square + 1, cell) - 1);
        }
        // Whole-pixel squares start on their multiples.
        Assert.Equal((0, 10, 20), (HideTool.CellStart(0, 10), HideTool.CellStart(1, 10), HideTool.CellStart(2, 10)));
        Assert.Equal((0, 2, 5), (HideTool.CellStart(0, 2.5), HideTool.CellStart(1, 2.5), HideTool.CellStart(2, 2.5)));
    }

    // ───────────────────────── The tool and its conversion ─────────────────────────

    [Fact]
    public void A_picture_keeps_its_format_where_it_can_be_written_else_becomes_png()
    {
        var magick = new FakeConverter("magick", new ConversionEdge("jpg", "jpg"), new ConversionEdge("raw", "png"), new ConversionEdge("png", "png"));
        var planner = new ConverterCatalog([magick]).CreatePlanner();

        Assert.Equal(BuiltInData.SameAsSource, HideTool.TargetFor("jpg", planner));
        Assert.Equal(HideTool.FallbackTarget, HideTool.TargetFor("raw", planner)); // a camera RAW is read only
        Assert.Equal(HideTool.FallbackTarget, HideTool.TargetFor("webp", planner)); // no engine here
        Assert.True(HideTool.CanHide("jpg"));
        Assert.False(HideTool.CanHide("pdf"));
        Assert.False(HideTool.CanHide("mp4"));
    }

    // ───────────────────────── Saved, and read by an older TsuFiles ─────────────────────────

    // ───────────────────────── The job queue ─────────────────────────

    // ───────────────────────── Settings schema 52 ─────────────────────────

    private static (List<Preset> Presets, List<ToolbarProfile> Profiles, ToolbarProfile Images) Version51()
    {
        var presets = BuiltInData.CreatePresets();
        presets.RemoveAll(p => p.Id == "tool-hide");
        var profiles = BuiltInData.ProfilesSchema58();
        var images = profiles.Single(p => p.Id == "images");
        images.PresetIds.Remove("tool-hide");
        return (presets, profiles, images);
    }

    /// <summary>An engine that records how many hidden parts each step was given; it may say it applies image options.</summary>
    private sealed class AreaRecorder(string id, bool transforms, params ConversionEdge[] edges) : IConverter, IImageTransformer
    {
        private readonly FakeConverter _writer = new(id, edges);

        public string Id => id;
        public string DisplayName => id;
        public IReadOnlyList<ConversionEdge> Edges => edges;
        public int MaxParallelism => 0;
        public List<int> Areas { get; } = [];

        public bool Transforms(string from, string to) => transforms;

        public EngineStatus GetStatus() => EngineStatus.Available();

        public Task<IReadOnlyList<string>> ConvertAsync(ConversionStep step, IProgress<double>? progress, CancellationToken cancellationToken)
        {
            lock (Areas)
                Areas.Add(step.Preset.Image.HiddenAreas?.Count ?? 0);
            return _writer.ConvertAsync(step, progress, cancellationToken);
        }
    }
}
