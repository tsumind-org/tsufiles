// TsuFiles: kiểm thử ngẫu nhiên (fuzz theo đột biến) cho các bộ đọc định dạng tự viết - đầu vào là tệp người dùng
// mở, nên là bề mặt tấn công chính của ứng dụng (docs/vi/KIEN-TRUC-BAO-MAT.md mục 2).
//
// Mỗi mục tiêu nhận các bản đột biến của một tệp hợp lệ (lật bit, ghi đè byte, chèn/xóa đoạn, số "nguy hiểm" như
// 0xFFFFFFFF ở vị trí ngẫu nhiên). Bộ đọc ĐƯỢC từ chối tệp hỏng bằng ngoại lệ thường, nhưng KHÔNG được:
//   - treo (quá TimeBudget mỗi tệp)              -> từ chối dịch vụ
//   - cấp phát quá AllocationBudget mỗi tệp      -> "bom" bộ nhớ
//   - tràn ngăn xếp / lỗi truy cập vùng nhớ      -> sập tiến trình (test host chết, CI báo đỏ)
//   - ném lỗi lập trình (NullReference, IndexOutOfRange, ...) -> dấu hiệu đọc ngoài biên chưa kiểm
// Bộ máy (đột biến, ngân sách thời gian/cấp phát, seed cố định, số vòng TSUFILES_FUZZ_ITERATIONS) ở
// tests/Shared/FuzzHarness.cs, dùng chung với tests/TsuFiles.Setup.Tests. ArchiveSafety được kiểm bằng thuộc tính:
// mọi đường dẫn trả về phải nằm trong thư mục gốc.

using System.IO.Compression;
using System.Text;
using TsuFiles.Engines.Archives;
using TsuFiles.Engines.Ebooks;
using TsuFiles.Engines.Icns;
using TsuFiles.Tests.Fuzz;

namespace TsuFiles.Engines.Tests;

public sealed partial class ForkFuzzTests : IDisposable
{
    private static int Iterations => FuzzHarness.Iterations;

    private readonly string _folder = Directory.CreateTempSubdirectory("tsufiles-fuzz-").FullName;

    public void Dispose()
    {
        try { Directory.Delete(_folder, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    // ───────────────────────── Mục tiêu ─────────────────────────

    [Fact]
    public void PalmDoc_decompression_survives_random_input()
    {
        var seed = EbookBuilders.PalmDocCompress(Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat("tsufiles fuzz ", 400))));
        Fuzz(nameof(PalmDocCompression), seed, data => PalmDocCompression.Decompress(data));
    }

    [Fact]
    public void Palm_database_survives_mutations()
    {
        var seed = EbookBuilders.PalmDb("fuzz", "BOOKMOBI", [new byte[64], Encoding.ASCII.GetBytes("record one"), new byte[300]]);
        Fuzz(nameof(PalmDatabase), seed, data =>
        {
            var db = PalmDatabase.Open(data);
            for (var i = 0; i < Math.Min(db.Count, 64); i++) _ = db.Record(i).Length;
        });
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(17480)]
    public void Mobi_reader_survives_mutations(int compression)
    {
        var seed = EbookBuilders.Mobi("<html><body><p>tsufiles <b>fuzz</b></p><mbp:pagebreak/><p>hai</p></body></html>", [],
            new EbookBuilders.MobiOptions(Compression: compression));
        FuzzFile("mobi", seed, path => MobiReader.ReadBook(path, _folder));
    }

    [Fact]
    public void Icns_parser_and_decoders_survive_mutations()
    {
        var argb = new byte[4 + 16 * 16 * 4];
        "ARGB"u8.CopyTo(argb);
        var seed = IcnsFile.Write([new IcnsEntry("ic04", argb), new IcnsEntry("is32", new byte[16 * 16 * 3]), new IcnsEntry("s8mk", new byte[256])]);
        Fuzz("ICNS", seed, data =>
        {
            foreach (var candidate in IcnsFile.Candidates(IcnsFile.Parse(data)))
                _ = candidate.Decode?.Invoke();
        });
    }

    [Fact]
    public void Archive_entry_paths_never_resolve_outside_the_root()
    {
        var root = Directory.CreateDirectory(Path.Combine(_folder, "root")).FullName;
        var fullRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root)) + Path.DirectorySeparatorChar;
        string[] pieces = ["..", ".", "a", "b.txt", "", " ", "...", "..∕", "C:", "\\\\?\\", "//", "\\", "%2e%2e", "\0",
            "con", "a:b", "~", "‮", "x\ty", "..%2f", "../", "..\\", "/etc", "\\\\server\\share"];
        var rng = new Random(0xA5C);
        for (var i = 0; i < Iterations * 25; i++)
        {
            var name = string.Join(rng.Next(3) switch { 0 => "/", 1 => "\\", _ => "" },
                Enumerable.Range(0, rng.Next(1, 7)).Select(_ => pieces[rng.Next(pieces.Length)]));
            string resolved;
            try
            {
                resolved = ArchiveSafety.ResolveEntryPath(root, name, "fuzz.zip");
            }
            catch (Exception ex) when (ex is not (NullReferenceException or IndexOutOfRangeException))
            {
                continue;   // từ chối là đúng
            }
            Assert.True(resolved.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase),
                $"'{Escape(name)}' -> '{resolved}' nằm ngoài {fullRoot}");
            Assert.False(ArchiveSafety.IsUnsafePath(name), $"'{Escape(name)}' bị coi là không an toàn nhưng vẫn được giải");
        }
    }

    // ───────────────────────── Bộ máy fuzz (tests/Shared/FuzzHarness.cs) ─────────────────────────

    private void FuzzFile(string extension, byte[] seed, Action<string> read) =>
        FuzzHarness.FuzzFile(extension, Path.Combine(_folder, "input." + extension), seed, read);

    private static void Fuzz(string target, byte[] seed, Action<byte[]> read) => FuzzHarness.Fuzz(target, seed, read);

    private static void Run(string label, byte[] input, Action read, bool seedMustPass = true) =>
        FuzzHarness.Run(label, input, read, seedMustPass);

    private static string Escape(string s) => FuzzHarness.Escape(s);
}
