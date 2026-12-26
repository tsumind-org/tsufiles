// "Pixelate / blur" through the real image engine: the parts become squares of their average colour, a blur that leaves
// none of their detail or opaque black boxes, each part as its own style says, the rest of the picture keeps every
// pixel, the parts land on the picture as it is seen (EXIF orientation), the format stays, and the previews a file
// carries of the uncovered picture go.

using ImageMagick;
using TsuFiles.Core.Conversion;
using TsuFiles.Core.Presets;
using TsuFiles.Engines.Magick;

namespace TsuFiles.Engines.Tests;

public class HideAreasTests(EngineFixture fx) : IClassFixture<EngineFixture>
{
    private static Preset Hide(HideStyle style, int strength, params HiddenArea[] areas)
    {
        var tool = BuiltInData.CreatePresets().Single(p => p.Id == "tool-hide");
        HideTool.Remember(tool, style, strength);
        return HideTool.ConversionOf(tool, BuiltInData.SameAsSource, areas);
    }

    private static HiddenArea Area(double x, double y, double w, double h) => new() { X = x, Y = y, Width = w, Height = h };

    /// <summary>A picture of random grey noise: every pixel differs from its neighbours, the hardest thing to cover.</summary>
    private static MagickImage Noise(uint width, uint height, int seed = 7)
    {
        var random = new Random(seed);
        var pixels = new byte[width * height * 3];
        random.NextBytes(pixels);
        var image = new MagickImage(MagickColors.Black, width, height);
        image.ImportPixels(pixels, new PixelImportSettings(width, height, StorageType.Char, PixelMapping.RGB));
        return image;
    }

    private async Task<string> RunAsync(string input, Preset preset)
    {
        var job = await fx.ConvertAsync([input], preset);
        Assert.True(job.State == JobState.Completed, string.Join("; ", job.Files.Select(f => $"{f.ErrorKey} {f.ErrorDetail}")));
        return Assert.Single(job.Outputs);
    }

    private static byte[] Rgb(IMagickImage<byte> image) => image.GetPixels().ToByteArray(PixelMapping.RGB)!;

    [Fact]
    public void A_light_blur_would_keep_the_detail_this_one_takes()
    {
        // The reason for the size: a blur of a pixel and a half leaves strokes of a desktop screenshot's text (4 px apart)
        // easy to tell, and sharpening would bring them back; the weakest blur on that screenshot (1920 × 1080) leaves
        // no more than the rounding of a level of 255 of them.
        var data = new byte[400 * 200 * 3];
        for (var y = 0; y < 200; y++)
            for (var x = 0; x < 400; x++)
                data[(y * 400 + x) * 3] = data[(y * 400 + x) * 3 + 1] = data[(y * 400 + x) * 3 + 2] = (byte)(x / 4 % 2 == 0 ? 0 : 255);
        using var stripes = new MagickImage(MagickColors.White, 400, 200);
        stripes.ImportPixels(data, new PixelImportSettings(400, 200, StorageType.Char, PixelMapping.RGB));

        double Contrast(double sigma)
        {
            using var copy = stripes.Clone();
            AreaHider.Blur(copy, (0, 0, 400, 200), sigma);
            var row = copy.GetPixels().ToByteArray(0, 100, 400, 1, PixelMapping.RGB)!;
            var values = Enumerable.Range(100, 200).Select(x => (double)row[x * 3]).ToList();
            return values.Max() - values.Min();
        }

        var light = Contrast(1.5);
        var weakest = Contrast(HideTool.EffectSize(HideTool.MinStrength, 1920, 1080));
        Assert.True(light > 100, $"{light}");
        Assert.True(weakest <= 1, $"{weakest}");
    }

    [Fact]
    public void The_window_shows_what_the_file_gets()
    {
        // The preview covers the whole picture with the same squares the conversion lays on a part.
        using var picture = Noise(320, 240);
        using var preview = picture.Clone();
        var cell = Math.Round(HideTool.EffectSize(5, 320, 240));
        Assert.Equal(10, cell);
        AreaHider.Cover(preview, HideStyle.Pixelate, cell);
        using var converted = picture.Clone();
        AreaHider.Apply(converted, new ImageOptions { HideStrength = 5, HiddenAreas = [Area(0.25, 0.25, 0.5, 0.5)] });
        Assert.Equal(preview.GetPixels().ToByteArray(80, 60, 160, 120, PixelMapping.RGB),
            converted.GetPixels().ToByteArray(80, 60, 160, 120, PixelMapping.RGB));
    }

    [Fact]
    public void Previews_of_the_uncovered_picture_go_and_other_metadata_stays()
    {
        using var image = Noise(64, 64);
        image.SetProfile(new ImageProfile("8bim", [0x38, 0x42, 0x49, 0x4D, 0x04, 0x0C, 0, 0, 0, 0, 0, 0]));
        image.SetProfile(new XmpProfile(System.Text.Encoding.UTF8.GetBytes(
            "<x:xmpmeta xmlns:x=\"adobe:ns:meta/\"><rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\">" +
            "<rdf:Description xmlns:xmp=\"http://ns.adobe.com/xap/1.0/\"><xmp:Thumbnails>thumb</xmp:Thumbnails></rdf:Description>" +
            "</rdf:RDF></x:xmpmeta>")));
        var exif = new ExifProfile();
        exif.SetValue(ExifTag.Make, "Phone");
        image.SetProfile(exif);

        AreaHider.Apply(image, new ImageOptions { HiddenAreas = [Area(0.1, 0.1, 0.5, 0.5)] });

        Assert.False(image.HasProfile("8bim"));
        Assert.Null(image.GetXmpProfile());
        Assert.Equal("Phone", image.GetExifProfile()?.GetValue(ExifTag.Make)?.Value);

        // Without parts nothing is touched.
        using var untouched = Noise(64, 64);
        untouched.SetProfile(new ImageProfile("8bim", [0x38, 0x42, 0x49, 0x4D, 0x04, 0x0C, 0, 0, 0, 0, 0, 0]));
        AreaHider.Apply(untouched, new ImageOptions());
        Assert.True(untouched.HasProfile("8bim"));
    }
}
