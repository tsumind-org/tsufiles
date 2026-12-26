// "Trim transparent borders" (issue #332): a copy cropped to the visible pixels, run through the real image engine.

using ImageMagick;
using TsuFiles.Core.Conversion;
using TsuFiles.Core.Presets;

namespace TsuFiles.Engines.Tests;

public class TrimTransparentTests(EngineFixture fx) : IClassFixture<EngineFixture>
{
    private static Preset Trim => new() { TargetFormat = BuiltInData.SameAsSource, Image = { TrimTransparent = true }, Output = { FileNamePattern = "{name}_trimmed" } };

    private async Task<string> RunAsync(string input)
    {
        var job = await fx.ConvertAsync([input], Trim);
        Assert.True(job.State == JobState.Completed, string.Join("; ", job.Files.Select(f => $"{f.ErrorKey} {f.ErrorDetail}")));
        return Assert.Single(job.Outputs);
    }

    /// <summary>A transparent <paramref name="width"/> × <paramref name="height"/> picture with an opaque box.</summary>
    private static string MakePicture(string folder, string name, MagickFormat format, uint width, uint height, int x, int y, uint w, uint h)
    {
        using var image = new MagickImage(MagickColors.Transparent, width, height);
        image.Draw(new ImageMagick.Drawing.Drawables().FillColor(MagickColors.Coral).Rectangle(x, y, x + w - 1, y + h - 1));
        var path = Path.Combine(folder, name);
        image.Write(path, format);
        return path;
    }

    [Fact]
    public void A_picture_without_transparency_or_fully_transparent_is_left_alone()
    {
        using var opaque = new MagickImage(MagickColors.Teal, 40, 30);
        TsuFiles.Engines.Magick.ImageEncoder.TrimTransparentBorders(opaque);
        Assert.Equal((40u, 30u), (opaque.Width, opaque.Height));

        using var empty = new MagickImage(MagickColors.Transparent, 40, 30);
        TsuFiles.Engines.Magick.ImageEncoder.TrimTransparentBorders(empty);
        Assert.Equal((40u, 30u), (empty.Width, empty.Height));
    }
}
