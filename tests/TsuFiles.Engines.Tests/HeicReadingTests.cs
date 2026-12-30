// HEIC is read (iPhone photos), never written. The sample is a made-up picture of two colours, encoded beforehand:
// nothing TsuFiles ships writes HEIC.

using ImageMagick;
using PdfSharp.Pdf.IO;
using TsuFiles.Core.Conversion;
using TsuFiles.Core.Presets;
using TsuFiles.Engines.Ocr;

namespace TsuFiles.Engines.Tests;

public class HeicReadingTests(EngineFixture fx) : IClassFixture<EngineFixture>
{
    /// <summary>64 × 40: the left half #7F77DD, the right half #1D9E75.</summary>
    private const string Sample = "AAAAHGZ0eXBoZWljAAAAAG1pZjFoZWljbWlhZgAAAb5tZXRhAAAAAAAAACFoZGxyAAAAAAAAAABwaWN0AAAAAAAAAAAAAAAAAAAAADRpbG9jAAAAAERAAAIAAQAAAAAB4gABAAAAAAAAAFgAAgAAAAACOgABAAAAAAAAADIAAAA4aWluZgAAAAAAAgAAABVpbmZlAgAAAAABAABodmMxAAAAABVpbmZlAgAAAQACAABFeGlmAAAAAA5waXRtAAAAAAABAAAA/WlwcnAAAADdaXBjbwAAAHZodmNDAQNwAAAAkAAAAAAAHvAA/P34+AAADwNgAAEAGEABDAH//wNwAAADAJAAAAMAAAMAHroCQGEAAQAqQgEBA3AAAAMAkAAAAwAAAwAeoCCBBZbq5Ka5uAhoMCAAAAMDIAAAAwAhYgABAAZEAcFzwIkAAAATY29scm5jbHgAAQANAAaAAAAAFGlzcGUAAAAAAAAAQAAAAEAAAAAoY2xhcAAAAEAAAAABAAAAKAAAAAEAAAAAAAAAAv///+gAAAACAAAAEHBpeGkAAAAAAwgICAAAABhpcG1hAAAAAAAAAAEAAQWBAgMFhAAAABppcmVmAAAAAAAAAA5jZHNjAAIAAQABAAAAkm1kYXQAAABUKAGvE4D4EOGnf9aor/tBdX6I+Yn/8Qn//lnO/+VwkyBQB5dKfApzwhzYJXK5Au973hicneOFgWdmifhij+Kc0yAKt7tYEZ7IiswZlda8JHsZDZ7wAAAABkV4aWYAAE1NACoAAAAIAAEBDwACAAAADgAAABoAAAAAVHN1RmlsZXMgdGVzdAA=";

    private string MakeSample()
    {
        var path = Path.Combine(fx.NewFolder(), "photo.heic");
        File.WriteAllBytes(path, Convert.FromBase64String(Sample));
        return path;
    }

    private static string Done(ConversionJob job)
    {
        Assert.True(job.State == JobState.Completed, string.Join("; ", job.Files.Select(f => $"{f.ErrorKey} {f.ErrorDetail}")));
        return Assert.Single(job.Outputs);
    }

    [Fact]
    public void A_heic_photo_becomes_a_png_for_text_recognition()
    {
        var scratch = fx.NewFolder();

        Assert.Equal(("picture.png", "png"), TesseractConverter.CopyPicture(MakeSample(), "heic", scratch));

        using var image = new MagickImage(Path.Combine(scratch, "picture.png"));
        Assert.Equal((64u, 40u), (image.Width, image.Height));
        AssertClose(0x7F, 0x77, 0xDD, image, 12);
        AssertClose(0x1D, 0x9E, 0x75, image, 52);
    }

    [Fact]
    public void A_picture_tesseract_reads_is_copied_as_it_is()
    {
        var (source, scratch) = (EngineFixture.MakeImage(fx.NewFolder(), "ảnh chụp.JPG", MagickFormat.Jpeg), fx.NewFolder());

        Assert.Equal(("picture.jpg", "jpg"), TesseractConverter.CopyPicture(source, "jpg", scratch));

        Assert.Equal(File.ReadAllBytes(source), File.ReadAllBytes(Path.Combine(scratch, "picture.jpg")));
    }

    [Fact]
    public async Task A_heic_photo_becomes_a_one_page_pdf()
    {
        using var pdf = PdfReader.Open(Done(await fx.ConvertAsync([MakeSample()], new Preset { TargetFormat = "pdf" })), PdfDocumentOpenMode.Import);

        Assert.Equal(1, pdf.PageCount);
    }

    [Fact]
    public void Nothing_writes_heic() => Assert.Null(fx.Catalog.CreatePlanner().Plan("png", "heic"));

    private static void AssertClose(int red, int green, int blue, MagickImage image, int x)
    {
        using var pixels = image.GetPixels();
        var colour = pixels.GetPixel(x, 20).ToColor()!.ToByteArray();
        Assert.InRange(colour[0], red - 8, red + 8);
        Assert.InRange(colour[1], green - 8, green + 8);
        Assert.InRange(colour[2], blue - 8, blue + 8);
    }
}
