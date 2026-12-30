using ImageMagick;
using PdfSharp.Pdf.IO;
using TsuFiles.Core.Conversion;
using TsuFiles.Core.Presets;

namespace TsuFiles.Engines.Tests;

public class ImageAndPdfTests(EngineFixture fx) : IClassFixture<EngineFixture>
{
    private static void AssertDone(ConversionJob job)
    {
        var errors = string.Join("; ", job.Files.Where(f => f.State == FileState.Failed).Select(f => $"{f.ErrorKey} {f.ErrorDetail}"));
        Assert.True(job.State == JobState.Completed, $"{job.State}: {errors}");
        Assert.All(job.Outputs, o => Assert.True(new FileInfo(o).Length > 0, o));
    }

    /// <summary>
    /// An orange CMYK JPEG, as print work comes (#1055), with the U.S. Web Coated (SWOP) profile, or none (the formula).
    /// </summary>
    public static string MakeCmykJpeg(string folder, string name = "print.jpg", bool profile = true)
    {
        using var image = new MagickImage(MagickColors.Orange, 120, 80);
        image.SetProfile(ColorProfiles.SRGB);
        image.TransformColorSpace(ColorProfiles.SRGB, ColorProfiles.USWebCoatedSWOP);
        if (!profile)
            image.RemoveProfile("icc");
        var path = Path.Combine(folder, name);
        image.Write(path, MagickFormat.Jpeg);
        using (var check = new MagickImage(path))
            Assert.Equal(ColorSpace.CMYK, check.ColorSpace);
        return path;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_cmyk_jpeg_becomes_a_pdf_in_its_colours(bool profile)
    {
        // #1055: PDFsharp refuses CMYK JPEGs ("Unsupported image format").
        var dir = fx.NewFolder();
        var jpeg = MakeCmykJpeg(dir, profile: profile);

        var job = await fx.ConvertAsync([jpeg], new Preset { TargetFormat = "pdf" });

        AssertDone(job);
        // Orange is R 255, G 165, B 0; through a print profile it comes back a little duller, never another hue.
        AssertCentre(job.Outputs.Single(), c => c.R > 200 && c.G is > 100 and < 200 && c.B < 90);
    }

    /// <summary>A 3-frame animated GIF (red, green, blue; 20, 30 and 40 hundredths of a second, looping).</summary>
    private static string MakeAnimatedGif(string folder)
    {
        using var frames = new MagickImageCollection();
        foreach (var (color, delay) in new[] { (MagickColors.Red, 20u), (MagickColors.Lime, 30u), (MagickColors.Blue, 40u) })
            frames.Add(new MagickImage(color, 64, 48) { AnimationDelay = delay });
        var path = Path.Combine(folder, "anim.gif");
        frames.Write(path, MagickFormat.Gif);
        return path;
    }

    [Theory]
    [InlineData("gif", MagickFormat.Gif)]
    [InlineData("webp", MagickFormat.WebP)]
    public async Task An_animation_becomes_a_pdf_of_its_first_frame(string extension, MagickFormat format)
    {
        var source = MakeAnimatedGif(fx.NewFolder());
        if (format != MagickFormat.Gif)
        {
            using var frames = new MagickImageCollection(source);
            source = Path.ChangeExtension(source, extension);
            frames.Write(source, format);
        }

        var job = await fx.ConvertAsync([source], new Preset { TargetFormat = "pdf" });

        AssertDone(job);
        using (var pdf = PdfReader.Open(job.Outputs.Single(), PdfDocumentOpenMode.Import))
            Assert.Equal(1, pdf.PageCount);
        AssertCentre(job.Outputs.Single(), c => c.R > 200 && c.G < 60 && c.B < 60);
    }

    [Fact]
    public async Task A_photo_taken_sideways_stands_upright_in_the_pdf()
    {
        var source = Path.Combine(fx.NewFolder(), "phone.jpg");
        using (var image = new MagickImage(MagickColors.Teal, 120, 80))
        {
            var exif = new ExifProfile();
            exif.SetValue(ExifTag.Orientation, (ushort)Orientation.RightTop);
            image.SetProfile(exif);
            image.Orientation = Orientation.RightTop; // Magick writes this over the tag in the profile
            image.Write(source, MagickFormat.Jpeg);
        }
        using (var written = new MagickImage(source))
            Assert.Equal(Orientation.RightTop, written.Orientation);

        var job = await fx.ConvertAsync([source], new Preset { TargetFormat = "pdf" });

        AssertDone(job);
        using var page = EngineFixture.DrawPage(job.Outputs.Single());
        Assert.True(page.Height > page.Width, $"{page.Width} x {page.Height}");
    }

    private static void AssertCentre(string pdf, Func<IMagickColor<byte>, bool> expected)
    {
        using var page = EngineFixture.DrawPage(pdf);
        var colour = page.GetPixels().GetPixel((int)page.Width / 2, (int)page.Height / 2)!.ToColor()!;
        Assert.True(expected(colour), $"centre is {colour}");
    }

    [Fact]
    public async Task Every_page_of_a_tiff_becomes_a_pdf_page()
    {
        var dir = fx.NewFolder();
        var tiff = EngineFixture.MakeMultiPageTiff(dir, 2);

        var toPdf = await fx.ConvertAsync([tiff], new Preset { TargetFormat = "pdf" });
        AssertDone(toPdf);
        using (var pdf = PdfReader.Open(toPdf.Outputs.Single(), PdfDocumentOpenMode.Import))
            Assert.Equal(2, pdf.PageCount);
    }

    /// <summary>
    /// A black square on white, written with the given PNG bit depth and colour type, or as a black-and-white TIFF
    /// (a fax or a scan) when <paramref name="name"/> ends in .tif.
    /// </summary>
    internal static string MakeScan(string folder, string name, string bitDepth = "1", string colorType = "0")
    {
        using var image = new MagickImage(MagickColors.White, 64, 48);
        image.Draw(new ImageMagick.Drawing.Drawables().FillColor(MagickColors.Black).Rectangle(10, 10, 40, 30));
        var path = Path.Combine(folder, name);
        if (name.EndsWith(".tif", StringComparison.Ordinal))
        {
            image.Threshold(new Percentage(50));
            image.ColorType = ColorType.Bilevel;
            image.Depth = 1;
            image.Settings.Compression = CompressionMethod.Group4;
            image.Write(path, MagickFormat.Tiff);
            return path;
        }
        image.Settings.SetDefine(MagickFormat.Png, "bit-depth", bitDepth);
        image.Settings.SetDefine(MagickFormat.Png, "color-type", colorType);
        image.Write(path, MagickFormat.Png);
        return path;
    }

    [Theory]
    [InlineData("scan.png", "1", "0")]
    [InlineData("grey.png", "4", "0")]
    [InlineData("deep.png", "16", "2")]
    [InlineData("fax.tif", "", "")]
    public async Task Black_and_white_and_16_bit_pictures_go_into_a_pdf(string name, string bitDepth, string colorType)
    {
        // #605: PDFsharp refuses 1-, 2- and 4-bit grey and 16-bit PNGs ("Unsupported image format").
        var source = MakeScan(fx.NewFolder(), name, bitDepth, colorType);

        var job = await fx.ConvertAsync([source], new Preset { TargetFormat = "pdf" });

        AssertDone(job);
        using var pdf = PdfReader.Open(job.Outputs.Single(), PdfDocumentOpenMode.Import);
        Assert.Equal(1, pdf.PageCount);
    }

    [Fact]
    public void Pngs_pdfsharp_refuses_are_written_again_as_8_bit()
    {
        var folder = fx.NewFolder();
        foreach (var (bitDepth, colorType, refused) in new[] { ("1", "0", true), ("4", "0", true), ("16", "2", true), ("8", "0", false), ("8", "2", false) })
        {
            var png = MakeScan(folder, $"{bitDepth}-{colorType}.png", bitDepth, colorType);
            Assert.Equal(refused, TsuFiles.Engines.Pdf.PdfPictures.NeedsReencoding(png));

            var readable = TsuFiles.Engines.Pdf.PdfPictures.Readable(png, Path.Combine(folder, "readable"));
            Assert.Equal(!refused, readable == png);
            Assert.False(TsuFiles.Engines.Pdf.PdfPictures.NeedsReencoding(readable));
            using var image = new MagickImage(readable);
            Assert.Equal((64u, 48u), (image.Width, image.Height));
            using var x = PdfSharp.Drawing.XImage.FromFile(readable);
        }

        var jpeg = EngineFixture.MakeImage(folder, "photo.jpg", MagickFormat.Jpeg);
        Assert.Equal(jpeg, TsuFiles.Engines.Pdf.PdfPictures.Readable(jpeg, folder));
    }

    [Fact]
    public async Task Merge_images_into_one_pdf()
    {
        var dir = fx.NewFolder();
        var a = EngineFixture.MakeImage(dir, "1.jpg", MagickFormat.Jpeg);
        var b = EngineFixture.MakeImage(dir, "2.png", MagickFormat.Png);
        var c = EngineFixture.MakeMultiPageTiff(dir, 2);

        var job = await fx.ConvertAsync([a, b, c], new Preset { TargetFormat = "pdf", Pdf = { MergeIntoSingle = true, PageSize = PdfPageSize.A4, MarginMm = 10 }, Output = { FileNamePattern = "{name}_merged" } });

        AssertDone(job);
        using var pdf = PdfReader.Open(job.Outputs.Single(), PdfDocumentOpenMode.Import);
        Assert.Equal(4, pdf.PageCount);
        Assert.Equal("1_merged.pdf", Path.GetFileName(job.Outputs.Single()));
    }

    [Fact]
    public async Task Split_pdf_by_page_range()
    {
        var dir = fx.NewFolder();
        var pdf = (await fx.ConvertAsync([EngineFixture.MakeMultiPageTiff(dir, 4)], new Preset { TargetFormat = "pdf" })).Outputs.Single();

        var job = await fx.ConvertAsync([pdf], new Preset
        {
            TargetFormat = "pdf",
            Pdf = { SplitPages = true, PageRange = "2-3" },
            Output = { Location = OutputLocation.Subfolder, SubfolderName = "{name}" },
        });

        AssertDone(job);
        Assert.Equal(["pages_p2.pdf", "pages_p3.pdf"], job.Outputs.Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }
}
