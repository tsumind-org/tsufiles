// TsuFiles: mục tiêu fuzz cho các bộ đọc nhị phân tự viết còn lại (Phase NN1-B, docs/THREAT_MODEL.md mục 4).
// Cùng bộ máy với ForkFuzzTests.cs: tệp gốc phải đọc được, bản đột biến được phép bị từ chối bằng ngoại lệ thường
// nhưng không được treo, cấp phát quá ngân sách hay ném lỗi lập trình.

using System.Text;
using ImageMagick;
using TsuFiles.Engines.Archives;
using TsuFiles.Engines.Geo;
using TsuFiles.Engines.Magick;
using TsuFiles.Engines.Media;

namespace TsuFiles.Engines.Tests;

public sealed partial class ForkFuzzTests
{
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

    [Fact]
    public void Inputs_the_fuzzer_found_are_refused_quickly()
    {
        var apng = Path.Combine(_folder, "huge.apng");
        File.WriteAllBytes(apng, Convert.FromBase64String(ApngHugeCanvas));
        Run("APNG khung khổng lồ", [], () => Assert.Throws<InvalidDataException>(() => Apng.Read(apng)));

        var tall = Path.Combine(_folder, "tall.apng");
        File.WriteAllBytes(tall, Convert.FromBase64String(ApngTallCanvas));
        Run("APNG khung quá cao", [], () => Assert.Throws<InvalidDataException>(() => Apng.Read(tall)));
    }
}
