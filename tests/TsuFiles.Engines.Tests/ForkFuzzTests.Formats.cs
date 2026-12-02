// TsuFiles: mục tiêu fuzz cho các bộ đọc nhị phân tự viết còn lại (Phase NN1-B, docs/THREAT_MODEL.md mục 4).
// Cùng bộ máy với ForkFuzzTests.cs: tệp gốc phải đọc được, bản đột biến được phép bị từ chối bằng ngoại lệ thường
// nhưng không được treo, cấp phát quá ngân sách hay ném lỗi lập trình.

using System.Text;
using ImageMagick;
using TsuFiles.Engines.Archives;
using TsuFiles.Engines.Geo;
using TsuFiles.Engines.Magick;
using TsuFiles.Engines.Media;
using TsuFiles.Engines.Models3D;

namespace TsuFiles.Engines.Tests;

public sealed partial class ForkFuzzTests
{
    [Theory]
    [InlineData("stl")]
    [InlineData("ply")]
    [InlineData("obj")]
    [InlineData("glb")]
    [InlineData("3mf")]
    public void Model_readers_survive_mutations(string format)
    {
        var folder = Directory.CreateDirectory(Path.Combine(_folder, "seed-" + format)).FullName;
        var seed = File.ReadAllBytes(ModelBuilders.Save(ModelBuilders.Cube(), folder, "cube", format));
        FuzzFile(format, seed, path => ModelBuilders.Load(path, format));
    }

    [Fact]
    public void Fbx_parser_survives_mutations()
    {
        var path = Path.Combine(_folder, "seed.fbx");
        FbxBuilder.WriteBinary(path, FbxBuilder.CubeScene());
        FuzzFile("fbx", File.ReadAllBytes(path), p => FbxFormat.Read(p, null, CancellationToken.None));
    }

    [Fact]
    public void Fit_reader_survives_mutations()
    {
        FitBuilder.FitField[] point = [FitBuilder.U32(253, 1_000_000_000), FitBuilder.S32(0, 0x20000000), FitBuilder.S32(1, 0x40000000), FitBuilder.U16(2, 3000)];
        var seed = new FitBuilder().FileId().Define(0, 20, fields: point).Message(0, point).Message(0, point).Build();
        FuzzFile("fit", seed, path => FitFormat.Read(path, CancellationToken.None));
    }

    [Fact]
    public void Alz_reader_survives_mutations()
    {
        var path = Path.Combine(_folder, "seed.alz");
        ArchiveBuilders.WriteAlz(path, [new("a.txt", Encoding.UTF8.GetBytes("tsufiles fuzz")), new("thu-muc/b.txt", new byte[200])]);
        var target = Path.Combine(_folder, "alz-out");
        FuzzFile("alz", File.ReadAllBytes(path), p =>
        {
            if (Directory.Exists(target)) Directory.Delete(target, recursive: true);
            AlzReader.Extract(p, Directory.CreateDirectory(target).FullName, CancellationToken.None);
        });
    }

    [Fact]
    public void Egg_reader_survives_mutations()
    {
        var path = Path.Combine(_folder, "seed.egg");
        var text = Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat("tsufiles fuzz ", 40)));
        ArchiveBuilders.WriteEgg(path, [new("luu.txt", false, new ArchiveBuilders.EggBlock(text, 0)),
            new("nen.txt", false, new ArchiveBuilders.EggBlock(text, 1))]);
        var target = Path.Combine(_folder, "egg-out");
        var work = Directory.CreateDirectory(Path.Combine(_folder, "egg-work")).FullName;
        FuzzFile("egg", File.ReadAllBytes(path), p =>
        {
            if (Directory.Exists(target)) Directory.Delete(target, recursive: true);
            EggReader.ExtractAsync(p, Directory.CreateDirectory(target).FullName, null, work, CancellationToken.None).GetAwaiter().GetResult();
        });
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void Dicom_reader_survives_mutations(bool implicitVr, bool nested)
    {
        var seed = new DicomBuilder { Width = 16, Height = 8, ImplicitVr = implicitVr, NestedSequence = nested }.Build();
        FuzzFile("dcm", seed, path => Dicom.TryRead(path)?.Dispose());
    }

    [Fact]
    public void Fits_reader_survives_mutations()
    {
        static byte[] Block(string text) => Encoding.ASCII.GetBytes(text.PadRight((text.Length + 2879) / 2880 * 2880));
        var header = string.Concat(new[] { "SIMPLE  =                    T", "BITPIX  =                    8", "NAXIS   =                    2",
            "NAXIS1  =                    8", "NAXIS2  =                    4", "END" }.Select(card => card.PadRight(80)));
        var data = new byte[2880];
        for (var i = 0; i < 32; i++) data[i] = (byte)(i * 8);
        FuzzFile("fits", [.. Block(header), .. data], path => Fits.Read(path, CancellationToken.None));
    }

    [Fact]
    public void Apng_reader_survives_mutations()
    {
        using var red = new MagickImage(MagickColors.Red, 4, 4);
        using var blue = new MagickImage(MagickColors.Blue, 2, 2);
        var seed = ApngBuilder.Build(4, 4, plays: 0, hiddenDefault: null,
        [
            new(red, 0, 0, 1, 10, ApngBuilder.DisposeNone, ApngBuilder.BlendSource),
            new(blue, 1, 1, 1, 10, ApngBuilder.DisposePrevious, ApngBuilder.BlendOver),
        ]);
        FuzzFile("apng", seed, path =>
        {
            if (Apng.IsAnimated(path)) Apng.Read(path).Dispose();
        });
    }

    [Fact]
    public void Movie_boxes_survive_mutations()
    {
        var hdlr = MovieBoxes.FullBox("hdlr", 0, 0, new byte[4], "vide"u8.ToArray(), new byte[12], "Video\0"u8.ToArray());
        var stsz = MovieBoxes.FullBox("stsz", 0, 0, new byte[4], [0, 0, 0, 3], new byte[12]);
        var trak = MovieBoxes.Box("trak", MovieBoxes.Box("mdia", hdlr, MovieBoxes.Box("minf", MovieBoxes.Box("stbl", stsz))));
        var moov = MovieBoxes.Box("moov", MovieBoxes.FullBox("mvhd", 0, 0, new byte[96]), trak);
        Fuzz(nameof(MovieBoxes), moov, data =>
        {
            using var stream = new MemoryStream(data);
            var (_, payload) = MovieBoxes.ReadMovieHeader(stream);
            _ = MovieBoxes.VideoSampleCount(payload);
            foreach (var (type, child) in MovieBoxes.Children(payload))
                if (type == "trak") _ = MovieBoxes.HandlerOf(child);
        });
    }

    // Đầu vào fuzz đã tìm ra lỗi (02/12/2026): giữ làm test hồi quy.
    private const string ApngHugeCanvas = "iVBORw0KGgoAAAANSUhEUgAAAASIAAAECAIAAACp8Z5+AAAACGFjVEwAAAACAAAAAPONk3AAAAAaZmNUTAAAAAAAAAAEAIAAAAAAAAAAAAAAAAEACgAAV3ID4QAAABVJREFUCNdj/M/A8J8BCTAxoAHCAgAAAAD/Ldeu8wAAABpmY1RMAAAAAQAAAAIAAAACAAAAAQAAAAEAAQAKAgFR77C0AAAAGGZkQVQAAAACCNdjZGD4/5+BgYGBiQEKAB0ZAgLB28INAAAAAEl/AAAAQmCC";   // IHDR 4 x 2,28 tỉ điểm ảnh: treo
    private const string ApngTallCanvas = "iVBORw0KGgoAAAANSUhEUgAAAAQACAAECAYAAACp8Z5+AAAACGFjVEwAAAACAAAAAPONk3AAAAAaZmNUTAAAAAAAAAAEAAAABAAAAAAAAAAAAAEACgAAV3ID4QAAABVJREFUCNdj/M/A8J8BCTAxoAHCAgCD0QIGLdeu8wAAABpmY1RMAA==";   // khung 4 x 524 292: treo vài phút (chi phí theo hàng)
    private const string EggHugeName =
        "RUdHQQABeFY0EgAAAAAiguII45CFCgAAAAAwAgAAAAAAAKyRhQpLBwBsdfYkRACwM7M5MHlz02NILjXr5KgbNBdT0jg3Qs8Hz6aIPB91LnR4dAuVhiwACQAAUejlC0LXASAiguIIEwy1AgAAMAIAADACAAB9P4QuIoLiCHRzdWZpbGVzIGZ1enogdHN1ZmlsZXP/////eiB0c3VmaWxlcyBmdXp6IHRzdWZpbGVzIGZ1enogdHN1ZmlsZXMgZnV6eiB0c3VmaWxlcyBmdXp6IHRzdWZpbGVzIGZ1enogdHN1ZmlsZXMgZmZpbGVzIGZ1enog45CFCgEAAAAwAgAAAAAAAKyRhQoABwBuZW4udHh0C5WGLAAJAABR6OULQtcBICKC4ggTDLUCAQAwAgAAGQAAAH0/hC4iguIIKykuTcvMSS1WSCutqlIoGeWNhoQCvlQAACKC4gh1enogdHN1ZmlsZXMiZnV6eiB0c3VmaWxlcyBmdXp6IHRzdWZpbGVzIGZ1enogdHN1ZmlsZXMgZnV6eiB0c3VmaWxlcyBmdXp6IHRzdWZpbGVzIGZ1enogdHN1ZmlsZXMgZnV6eiB0c3VmaWxlcyBmdXp6IHRzdWZpbGVzIGZ1enogdHN1ZmlsZXMgZnV6eiB0c3VmaWxlcyBmdXp6IHRzdWZpbGVzIGZ1enogdHN1ZmlsZXMgZnV6eiB0c3VmaWxlcyBmdXp6IHRzdWZpbGVzIGZ1enogdHN1ZmlsZXMgZnV6eiB0c3VmaWxlcyBmdXp6IHRzdWZpbGVzIGZ1enogdHN1ZmlsZXMgZnV6eiB0c3VmaWxlcyBmdXp6IHRzdWZpbGVzIGZ1enogdHN1ZmlsZXMgZnV6eiB0c3VmaWxlcyBmdXp6IHRzdWZpbGVzIGZ1enogdHN1ZmlsZXMgZnV6eiB0c3VmaWxlcyBmdXp6IHRzdWZpbGVzIGZ1enogdHN1ZmlsZXMgZnV6eiB0c3VmaWxlcyBmdXp6IHRzdWZpbGVzIGZ1enogdHN1ZmlsZXMgZnV6eiB0c3VmaWxlcyBmdXp6IOOQhQoBAAAAMAIAAAAAAACskYUKAAcAbmVuLnR4dAuVhiwACQAAUejlC0LXASAiguIIEwy1AgEAMAIAABkAAAB9P4QuIoLiCCspLk3LzEktVkgrrapSKBnljYaEAr5UAAAiguII";   // độ dài tên 32 bit: cấp phát 1,8 GiB

    [Fact]
    public void Inputs_the_fuzzer_found_are_refused_quickly()
    {
        var apng = Path.Combine(_folder, "huge.apng");
        File.WriteAllBytes(apng, Convert.FromBase64String(ApngHugeCanvas));
        Run("APNG khung khổng lồ", [], () => Assert.Throws<InvalidDataException>(() => Apng.Read(apng)));

        var tall = Path.Combine(_folder, "tall.apng");
        File.WriteAllBytes(tall, Convert.FromBase64String(ApngTallCanvas));
        Run("APNG khung quá cao", [], () => Assert.Throws<InvalidDataException>(() => Apng.Read(tall)));

        var egg = Path.Combine(_folder, "huge-name.egg");
        File.WriteAllBytes(egg, Convert.FromBase64String(EggHugeName));
        var target = Directory.CreateDirectory(Path.Combine(_folder, "huge-name-out")).FullName;
        var work = Directory.CreateDirectory(Path.Combine(_folder, "huge-name-work")).FullName;
        Run("EGG tên khổng lồ", [], () => Assert.ThrowsAny<InvalidDataException>(() =>
            EggReader.ExtractAsync(egg, target, null, work, CancellationToken.None).GetAwaiter().GetResult()));
    }
}
