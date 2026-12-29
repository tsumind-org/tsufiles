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
// tests/Shared/FuzzHarness.cs, dùng chung với tests/TsuFiles.Setup.Tests.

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
    public void Stamped_pdf_fields_survive_random_input()
    {
        var seed = PdfSignedLetterTests.Sample(_folder);
        Assert.NotNull(PdfSignedLetterTests.Stamped(seed));
        Fuzz(nameof(TsuFiles.Engines.Pdf.PdfStampedText), seed, data => PdfSignedLetterTests.Stamped(data));
    }

    // ───────────────────────── Bộ máy fuzz (tests/Shared/FuzzHarness.cs) ─────────────────────────

    private void FuzzFile(string extension, byte[] seed, Action<string> read) =>
        FuzzHarness.FuzzFile(extension, Path.Combine(_folder, "input." + extension), seed, read);

    private static void Fuzz(string target, byte[] seed, Action<byte[]> read) => FuzzHarness.Fuzz(target, seed, read);

    private static void Run(string label, byte[] input, Action read, bool seedMustPass = true) =>
        FuzzHarness.Run(label, input, read, seedMustPass);

    private static string Escape(string s) => FuzzHarness.Escape(s);
}
