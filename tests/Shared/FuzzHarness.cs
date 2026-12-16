// TsuFiles: bộ máy fuzz theo đột biến dùng chung cho mọi dự án test (liên kết bằng <Compile Include> trong .csproj,
// docs/THREAT_MODEL.md mục 4). Mục tiêu nằm trong lớp tên ForkFuzzTests của từng dự án test - fuzz.yml lọc theo tên đó.
//
// Mỗi mục tiêu nhận các bản đột biến của một đầu vào hợp lệ (lật bit, ghi đè byte, chèn/xóa đoạn, số "nguy hiểm" như
// 0xFFFFFFFF ở vị trí ngẫu nhiên). Bộ đọc ĐƯỢC từ chối đầu vào hỏng bằng ngoại lệ thường, nhưng KHÔNG được:
//   - treo (quá TimeBudget mỗi đầu vào)          -> từ chối dịch vụ
//   - cấp phát quá AllocationBudget mỗi đầu vào  -> "bom" bộ nhớ
//   - tràn ngăn xếp / lỗi truy cập vùng nhớ      -> sập tiến trình (test host chết, CI báo đỏ)
//   - ném lỗi lập trình (NullReference, IndexOutOfRange, ...) -> dấu hiệu đọc ngoài biên chưa kiểm
// Seed cố định theo tên mục tiêu: lỗi tái hiện được. Số vòng: biến môi trường TSUFILES_FUZZ_ITERATIONS (mặc định 200
// mỗi mục tiêu; workflow fuzz hằng tuần chạy nhiều hơn).

namespace TsuFiles.Tests.Fuzz;

internal static class FuzzHarness
{
    public static readonly TimeSpan TimeBudget = TimeSpan.FromSeconds(10);
    public const long AllocationBudget = 512L * 1024 * 1024;

    public static int Iterations =>
        int.TryParse(Environment.GetEnvironmentVariable("TSUFILES_FUZZ_ITERATIONS")
            ?? Environment.GetEnvironmentVariable("TSUDEV_FUZZ_ITERATIONS"), out var n) && n > 0 ? n : 200; // TMNC-EXCEPTION: tên cũ tới TM11

    /// <summary>Đọc <paramref name="seed"/> (phải được) rồi <see cref="Iterations"/> bản đột biến của nó.</summary>
    public static void Fuzz(string target, byte[] seed, Action<byte[]> read)
    {
        Run($"{target} seed", seed, () => read(seed));   // đầu vào gốc phải đọc được, nếu không fuzz vô nghĩa
        var rng = new Random(target.Aggregate(17, (h, c) => h * 31 + c));
        for (var i = 0; i < Iterations; i++)
        {
            var data = Mutate(seed, rng);
            Run($"{target} #{i}", data, () => read(data), seedMustPass: false);
        }
    }

    /// <summary>Như <see cref="Fuzz"/> nhưng ghi mỗi đầu vào ra <paramref name="path"/> cho bộ đọc nhận đường dẫn.</summary>
    public static void FuzzFile(string target, string path, byte[] seed, Action<string> read) =>
        Fuzz(target, seed, data =>
        {
            File.WriteAllBytes(path, data);
            read(path);
        });

    /// <summary>Lỗi lập trình: bộ đọc đọc ngoài biên/không kiểm null thay vì từ chối đầu vào hỏng.</summary>
    public static bool IsBug(Exception ex) => ex is NullReferenceException or IndexOutOfRangeException
        or AccessViolationException or InsufficientExecutionStackException or OutOfMemoryException
        or StackOverflowException or InvalidCastException or DivideByZeroException;

    public static void Run(string label, byte[] input, Action read, bool seedMustPass = true)
    {
        // Luồng riêng: với Task.Run, thời gian chờ thread pool rảnh (runner bận, test khác giữ luồng) bị tính thành "treo".
        var task = Task.Factory.StartNew(() =>
        {
            var before = GC.GetAllocatedBytesForCurrentThread();
            try
            {
                read();
                return (Error: (Exception?)null, Allocated: GC.GetAllocatedBytesForCurrentThread() - before);
            }
            catch (Exception ex)
            {
                return (Error: ex, Allocated: GC.GetAllocatedBytesForCurrentThread() - before);
            }
        }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        if (!task.Wait(TimeBudget))
            Xunit.Assert.Fail($"{label}: treo quá {TimeBudget.TotalSeconds} giây. {Repro(input)}");
        var (error, allocated) = task.Result;
        Xunit.Assert.True(allocated <= AllocationBudget, $"{label}: cấp phát {allocated / (1024 * 1024)} MiB. {Repro(input)}");
        if (error is null) return;
        if (seedMustPass) Xunit.Assert.Fail($"{label}: đầu vào gốc không đọc được: {error}");
        if (IsBug(error))
            Xunit.Assert.Fail($"{label}: {error.GetType().Name} - {error.Message}\n{error.StackTrace}\n{Repro(input)}");
    }

    public static string Repro(byte[] input) => input.Length <= 4096
        ? "Đầu vào (base64): " + Convert.ToBase64String(input)
        : $"Đầu vào {input.Length} byte, SHA-256 {Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(input))}";

    public static string Escape(string s) => string.Concat(s.Select(c => char.IsControl(c) || c > 0x7E ? $"\\u{(int)c:x4}" : c.ToString()));

    private static readonly uint[] Interesting = [0, 1, 0x7F, 0x80, 0xFF, 0x7FFF, 0x8000, 0xFFFF, 0x7FFFFFFF, 0x80000000, 0xFFFFFFFF];

    public static byte[] Mutate(byte[] seed, Random rng)
    {
        var data = new List<byte>(seed);
        var rounds = 1 + rng.Next(8);
        for (var r = 0; r < rounds; r++)
        {
            var at = data.Count == 0 ? 0 : rng.Next(data.Count);
            switch (rng.Next(7))
            {
                case 0 when data.Count > 0: data[at] ^= (byte)(1 << rng.Next(8)); break;
                case 1 when data.Count > 0: data[at] = (byte)rng.Next(256); break;
                case 2 when data.Count > 4:
                    var value = Interesting[rng.Next(Interesting.Length)];
                    var start = Math.Min(at, data.Count - 4);
                    var bigEndian = rng.Next(2) == 0;
                    for (var k = 0; k < 4; k++)
                        data[start + k] = (byte)(value >> (8 * (bigEndian ? 3 - k : k)));
                    break;
                case 3: data.InsertRange(at, Enumerable.Range(0, rng.Next(1, 64)).Select(_ => (byte)rng.Next(256))); break;
                case 4 when data.Count > 1: data.RemoveRange(at, Math.Min(data.Count - at, rng.Next(1, 64))); break;
                case 5 when data.Count > 8:   // nhân đôi một đoạn (lặp cấu trúc)
                    var len = Math.Min(data.Count - at, rng.Next(1, 256));
                    data.InsertRange(rng.Next(data.Count), data.GetRange(at, len));
                    break;
                case 6 when data.Count > 1: data.RemoveRange(at, data.Count - at); break;   // cắt cụt
            }
        }
        return [.. data];
    }
}
