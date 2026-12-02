// TsuFiles: fuzz gói cài đặt gắn sau Setup.exe (SetupPayload, docs/THREAT_MODEL.md mục 4). Bộ máy dùng chung:
// tests/Shared/FuzzHarness.cs. Setup.exe tải từ mạng là đầu vào không tin cậy cho tới khi trailer, băm bản kê và băm
// dữ liệu nén đều khớp: bộ đọc phải từ chối mọi bản hỏng bằng InvalidDataException/IOException, không treo, không cấp
// phát quá ngân sách, và bản kê nào được chấp nhận cũng chỉ trỏ vào trong thư mục cài.

using TsuFiles.Setup.Payload;
using TsuFiles.Tests.Fuzz;

namespace TsuFiles.Setup.Tests;

public sealed class ForkFuzzTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    private string SeedSetup()
    {
        _temp.Write("app/TsuFiles.exe", "TsuFiles");
        _temp.Write("app/data/vi.json", "{\"xin\":\"chào\"}");
        var program = _temp.Sub("program.exe");
        File.WriteAllBytes(program, PayloadTests.MinimalPe(0, 0));
        var setup = _temp.Sub("seed-setup.exe");
        SetupPayload.Write(program, _temp.Sub("app"), setup, "2.0.0", [], "", fast: true);
        return setup;
    }

    [Fact]
    public void Setup_payload_reader_survives_mutations()
    {
        var seed = File.ReadAllBytes(SeedSetup());
        var output = _temp.Sub("out");
        FuzzHarness.FuzzFile("setup", _temp.Sub("input.exe"), seed, path =>
        {
            if (Directory.Exists(output))
                Directory.Delete(output, recursive: true);
            using var payload = SetupPayload.Open(path);
            if (payload is null)
                return;
            payload.Verify(cancellation: TestContext.Current.CancellationToken);
            payload.ExtractTo(Directory.CreateDirectory(output).FullName, cancellation: TestContext.Current.CancellationToken);
        });
    }

    [Fact]
    public void Accepted_manifests_only_name_files_inside_the_install_folder()
    {
        byte[] seed;
        using (var payload = SetupPayload.Open(SeedSetup())!)
            seed = payload.Manifest.ToJson();
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(_temp.Sub("install"))) + Path.DirectorySeparatorChar;
        var escapes = new List<string>();
        FuzzHarness.Fuzz("manifest", seed, data =>
        {
            foreach (var file in PayloadManifest.FromJson(data).Files)
            {
                var full = Path.GetFullPath(Path.Combine(root, file.Path));
                if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                    escapes.Add($"'{FuzzHarness.Escape(file.Path)}' -> {full}. {FuzzHarness.Repro(data)}");
            }
        });
        Assert.Empty(escapes);
    }
}
