// "Edit pictures" (#584): the conversion its window starts, the format a picture keeps, the choices kept in the tool, and
// the tool's place in a new library and in one from before settings schema 51.

using System.Text.Json;
using TsuFiles.Core.Conversion;
using TsuFiles.Core.Presets;
using TsuFiles.Core.Profiles;
using TsuFiles.Core.Settings;

namespace TsuFiles.Core.Tests;

public class ImageEditToolTests
{
    private static Preset Tool() => BuiltInData.ImageEditPresets().Single();

    [Theory]
    [InlineData(3.5, SizeUnit.Centimetres, 300, 413)]
    [InlineData(45, SizeUnit.Millimetres, 300, 531)]
    [InlineData(2, SizeUnit.Inches, 300, 600)]
    [InlineData(640, SizeUnit.Pixels, 300, 640)]
    public void A_printed_size_is_turned_into_pixels_and_back(double value, SizeUnit unit, int dpi, int pixels)
    {
        Assert.Equal(pixels, CustomImageSize.ToPixels(value, unit, dpi));
        Assert.Equal(value, CustomImageSize.FromPixels(pixels, unit, dpi), 1);
    }

    [Fact]
    public void A_picture_keeps_its_format_where_it_can_be_written_else_becomes_png()
    {
        var magick = new FakeConverter("magick", new ConversionEdge("png", "png"), new ConversionEdge("jpg", "jpg"),
            new ConversionEdge("exr", "png"), new ConversionEdge("png", "webp"));
        var planner = new ConverterCatalog([magick]).CreatePlanner();

        Assert.Equal(BuiltInData.SameAsSource, ImageEditTool.TargetFor("png", BuiltInData.SameAsSource, planner));
        Assert.Equal(BuiltInData.SameAsSource, ImageEditTool.TargetFor("jpg", BuiltInData.SameAsSource, planner));
        Assert.Equal("png", ImageEditTool.TargetFor("exr", BuiltInData.SameAsSource, planner)); // OpenEXR is only read
        Assert.Equal("webp", ImageEditTool.TargetFor("png", "webp", planner));
        Assert.True(ImageEditTool.CanEdit("png"));
        Assert.False(ImageEditTool.CanEdit("mp4"));
        Assert.False(ImageEditTool.CanEdit("pdf"));
    }

    [Fact]
    public void The_formats_offered_are_those_a_picture_can_be_written_in()
    {
        // HEIC is written with the FFmpeg download: without it, not offered.
        var magick = new FakeConverter("magick", new ConversionEdge("png", "jpg"), new ConversionEdge("png", "webp"),
            new ConversionEdge("exr", "png"), new ConversionEdge("jpg", "ico"));
        var planner = new ConverterCatalog([magick]).CreatePlanner();

        Assert.Equal(["png", "jpg", "webp", "ico"], ImageEditTool.TargetsFrom(["png", "exr", "jpg"], planner));
        Assert.Equal(["ico"], ImageEditTool.TargetsFrom(["jpg"], planner));
        Assert.DoesNotContain("heic", ImageEditTool.TargetsFrom(["png"], planner));
    }

    // ───────────────────────── Settings schema 51 ─────────────────────────
}
