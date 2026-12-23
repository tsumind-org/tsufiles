// Phase CN2c-1 - cập nhật một chạm (APP_INTEGRITY.md 2.7): Huỷ giữa chừng, lỗi một câu theo giai đoạn, không tự mở trình
// duyệt. Ca (a)-(f) của mục 2.7 chạy trọn UpdateAsync trên Windows với mạng giả; mọi khoá ở đây sinh cho test rồi bỏ.

using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using TsuFiles.App.Services;

namespace TsuFiles.App.Tests;

public sealed class UpdateOneTouchTests : IDisposable
{
    private const string Base = "https://example.test/v99.9.9/";
    private const string Setup = "Filee-99.9.9-win-Setup.exe";
    private const string SumsName = "Filee-99.9.9-SHA256SUMS.txt";

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "tsufiles-cn2c-" + Guid.NewGuid().ToString("N"));
    private readonly ECDsa _key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private readonly List<ProcessStartInfo> _started = [];
    private int _failedEvents;

    public void Dispose()
    {
        _key.Dispose();
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    // (a) phần tải + kiểm: gói hợp lệ ⇒ chạy trình cài đặt từ thư mục tải (mở lại đúng màn hình: CN2c-2).
    [Fact]
    public async Task Valid_package_starts_the_installer()
    {
        var installer = RandomNumberGenerator.GetBytes(50_000);
        var updates = Windows(new Release(installer, Sums(installer), signWith: _key), installer.Length);

        await updates.UpdateAsync(TestContext.Current.CancellationToken);

        Assert.Equal(UpdateStep.Installing, updates.Step);
        Assert.Equal(UpdateFailure.None, updates.Failure);
        var run = Assert.Single(_started);
        Assert.Equal(Path.Combine(_folder, Setup), run.FileName);
        Assert.Equal(installer, File.ReadAllBytes(run.FileName));
        Assert.Equal(0, _failedEvents);
    }

    // (b) SHA-256 sai ⇒ dừng, không chạy gì, không sót tệp; bản đang chạy giữ nguyên.
    [Fact]
    public async Task Wrong_sha256_stops_with_the_verify_sentence()
    {
        var installer = RandomNumberGenerator.GetBytes(20_000);
        var sums = Sums(installer, hash: new string('0', 64));
        var updates = Windows(new Release(installer, sums, signWith: _key), installer.Length);

        await updates.UpdateAsync(TestContext.Current.CancellationToken);

        AssertStopped(updates, UpdateFailure.Verify);
        Assert.IsType<InvalidDataException>(updates.LastError);
    }

    // (c) chữ ký sai (khoá khác khoá updater ghim) ⇒ dừng trước khi tải bộ cài.
    [Fact]
    public async Task Wrong_signature_stops_before_the_download()
    {
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var installer = RandomNumberGenerator.GetBytes(20_000);
        var network = new Release(installer, Sums(installer), signWith: other);
        var updates = Windows(network, installer.Length);

        await updates.UpdateAsync(TestContext.Current.CancellationToken);

        AssertStopped(updates, UpdateFailure.Verify);
        Assert.IsType<UpdateVerificationException>(updates.LastError);
        Assert.Equal(0, network.InstallerRequests);
    }

    // (d) phiên bản trong gói ≤ bản đang chạy (bản cũ đã ký gắn vào thẻ mới) ⇒ dừng.
    [Fact]
    public async Task Older_version_in_the_package_stops()
    {
        const string old = "Filee-1.0.0-win-Setup.exe";
        var installer = RandomNumberGenerator.GetBytes(20_000);
        var network = new Release(installer, Sums(installer, name: old), signWith: _key);
        var updates = Windows(network, installer.Length, old);

        await updates.UpdateAsync(TestContext.Current.CancellationToken);

        AssertStopped(updates, UpdateFailure.Verify);
        Assert.Contains("not a newer version", updates.LastError!.Message);
        Assert.Equal(0, network.InstallerRequests);
    }

    // (f) mô tả gói (SHA256SUMS) ký đúng nhưng phiên bản khác `latest` của bản kê có chữ ký ⇒ dừng trước khi tải bộ cài; cả
    // bản cũ hơn lẫn mới hơn bản kê đòi đều bị từ chối.
    [Theory]
    [InlineData("99.9.8")]
    [InlineData("99.10.0")]
    public async Task Signed_package_that_is_not_the_manifest_latest_stops(string manifestLatest)
    {
        var installer = RandomNumberGenerator.GetBytes(20_000);
        var network = new Release(installer, Sums(installer), signWith: _key);
        var updates = Windows(network, installer.Length);
        updates.SignedLatest = () => manifestLatest;

        await updates.UpdateAsync(TestContext.Current.CancellationToken);

        AssertStopped(updates, UpdateFailure.Verify);
        Assert.Contains("signed version manifest", updates.LastError!.Message);
        Assert.Equal(0, network.InstallerRequests);
    }

    // (f) mặt kia: bản kê đòi đúng phiên bản trong gói (viết khác chữ số 0 vẫn là một bản) ⇒ cài như thường.
    [Theory]
    [InlineData("99.9.9")]
    [InlineData("99.9.0009")]
    public async Task Signed_package_that_is_the_manifest_latest_installs(string manifestLatest)
    {
        var installer = RandomNumberGenerator.GetBytes(20_000);
        var updates = Windows(new Release(installer, Sums(installer), signWith: _key), installer.Length);
        updates.SignedLatest = () => manifestLatest;

        await updates.UpdateAsync(TestContext.Current.CancellationToken);

        Assert.Equal(UpdateStep.Installing, updates.Step);
        Assert.Single(_started);
    }

    // (e) Huỷ giữa chừng ⇒ về trạng thái trước (Idle, không phải lỗi), không còn tệp tạm, không chạy trình cài đặt.
    [Fact]
    public async Task Cancel_midway_returns_to_idle_without_leftovers()
    {
        var installer = RandomNumberGenerator.GetBytes(200_000);
        var network = new Release(installer, Sums(installer), signWith: _key, stallAfterFirstChunk: true);
        var updates = Windows(network, installer.Length);

        var update = updates.UpdateAsync(TestContext.Current.CancellationToken);
        await network.FirstChunkSent.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.Equal(UpdateStep.Downloading, updates.Step);
        Assert.Contains(Directory.GetFiles(_folder), f => f.EndsWith(".part", StringComparison.Ordinal));

        updates.CancelUpdate();
        await update.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        Assert.Equal(UpdateStep.Idle, updates.Step);
        Assert.Equal(UpdateFailure.None, updates.Failure);
        Assert.Empty(Directory.GetFiles(_folder));
        Assert.Empty(_started);
        Assert.Equal(0, _failedEvents);
    }

    [Fact]
    public async Task Network_failure_has_the_download_sentence()
    {
        var installer = RandomNumberGenerator.GetBytes(1_000);
        var network = new Release(installer, Sums(installer), signWith: _key, installerStatus: HttpStatusCode.BadGateway);
        var updates = Windows(network, installer.Length);

        await updates.UpdateAsync(TestContext.Current.CancellationToken);

        AssertStopped(updates, UpdateFailure.Download);
    }

    [Fact]
    public async Task Retry_after_a_failure_clears_it()
    {
        var installer = RandomNumberGenerator.GetBytes(5_000);
        var network = new Release(installer, Sums(installer), signWith: _key, installerStatus: HttpStatusCode.BadGateway);
        var updates = Windows(network, installer.Length);
        await updates.UpdateAsync(TestContext.Current.CancellationToken);
        Assert.Equal(UpdateFailure.Download, updates.Failure);

        network.InstallerStatus = HttpStatusCode.OK;
        await updates.UpdateAsync(TestContext.Current.CancellationToken);

        Assert.Equal(UpdateStep.Installing, updates.Step);
        Assert.Equal(UpdateFailure.None, updates.Failure);
        Assert.Single(_started);
    }

    // Huỷ trong lúc kiểm Authenticode (mạng chậm) rồi bước kiểm ném lỗi: vẫn về Idle, không ngoại lệ lọt ra, bấm lại được.
    [Fact]
    public async Task Cancel_while_a_check_fails_still_returns_to_idle()
    {
        var installer = RandomNumberGenerator.GetBytes(10_000);
        UpdateService? updates = null;
        updates = Windows(new Release(installer, Sums(installer), signWith: _key), installer.Length, signerOf: (path, _) =>
        {
            if (path == "TsuFiles.exe")
                return UpdateServiceTests.Publisher;
            updates!.CancelUpdate();
            return null; // bộ cài không ký ⇒ CheckPublisher ném UpdateVerificationException
        });

        await updates.UpdateAsync(TestContext.Current.CancellationToken);

        Assert.Equal(UpdateStep.Idle, updates.Step);
        Assert.False(updates.IsBusy);
        Assert.Empty(Directory.GetFiles(_folder));
        Assert.Empty(_started);
        Assert.Equal(0, _failedEvents);
    }

    // Tải bị cắt ngang (nhận thiếu byte) ⇒ lỗi Download, không sót .part.
    [Fact]
    public async Task Cut_off_download_leaves_no_part_file()
    {
        var installer = RandomNumberGenerator.GetBytes(10_000);
        var updates = Windows(new Release(installer, Sums(installer), signWith: _key), installer.Length + 500);

        await updates.UpdateAsync(TestContext.Current.CancellationToken);

        AssertStopped(updates, UpdateFailure.Download);
        Assert.IsType<IOException>(updates.LastError);
    }

    // CN2c-2: hỏi lưu/chờ chuyển đổi xong TRƯỚC khi Setup đóng app (2.7 bước 4) - chạy sau mọi bước kiểm, trước Setup.
    [Fact]
    public async Task Before_install_runs_after_the_checks_and_before_setup()
    {
        var installer = RandomNumberGenerator.GetBytes(10_000);
        var updates = Windows(new Release(installer, Sums(installer), signWith: _key), installer.Length);
        var order = new List<string>();
        updates.BeforeInstall = () =>
        {
            order.Add(File.Exists(Path.Combine(_folder, Setup)) ? "before (verified)" : "before (no file)");
            return Task.FromResult(true);
        };
        updates.StartProcess = psi =>
        {
            order.Add("setup");
            return null;
        };

        await updates.UpdateAsync(TestContext.Current.CancellationToken);

        Assert.Equal(["before (verified)", "setup"], order);
    }

    [Fact]
    public async Task User_who_keeps_working_stops_the_update_without_leftovers()
    {
        var installer = RandomNumberGenerator.GetBytes(10_000);
        var updates = Windows(new Release(installer, Sums(installer), signWith: _key), installer.Length);
        updates.BeforeInstall = () => Task.FromResult(false);

        await updates.UpdateAsync(TestContext.Current.CancellationToken);

        Assert.Equal(UpdateStep.Idle, updates.Step);
        Assert.Empty(_started);
        Assert.Empty(Directory.GetFiles(_folder));
        Assert.Equal(0, _failedEvents);
    }

    // Rà độc lập PR #230: bộ cài bị thay trong %TEMP% lúc hộp hỏi đang mở ⇒ không chạy Setup.
    [Fact]
    public async Task Installer_replaced_while_the_question_is_open_is_not_run()
    {
        var installer = RandomNumberGenerator.GetBytes(10_000);
        var updates = Windows(new Release(installer, Sums(installer), signWith: _key), installer.Length);
        updates.BeforeInstall = () =>
        {
            File.WriteAllText(Path.Combine(_folder, Setup), "not the verified installer");
            return Task.FromResult(true);
        };

        await updates.UpdateAsync(TestContext.Current.CancellationToken);

        AssertStopped(updates, UpdateFailure.Verify);
    }

    [Fact]
    public async Task Failing_preparation_stops_the_update_cleanly()
    {
        var installer = RandomNumberGenerator.GetBytes(10_000);
        var updates = Windows(new Release(installer, Sums(installer), signWith: _key), installer.Length);
        updates.BeforeInstall = () => throw new InvalidOperationException("owner window is closing");

        await updates.UpdateAsync(TestContext.Current.CancellationToken);

        Assert.Equal(UpdateStep.Idle, updates.Step);
        Assert.False(updates.IsBusy);
        Assert.Empty(_started);
        Assert.Empty(Directory.GetFiles(_folder));
    }

    [Fact]
    public void Cancel_without_an_update_does_nothing()
    {
        var updates = new UpdateService(NullLogger<UpdateService>.Instance, new Release([], [], signWith: null));
        updates.CancelUpdate();
        Assert.Equal(UpdateStep.Idle, updates.Step);
    }

    // CN2c-3: Setup kết thúc khi TsuFiles còn chạy (lỗi trước khi đóng app, vd. gói hỏng, thiếu dung lượng) ⇒ câu lỗi + Thử lại,
    // không còn coi như người dùng huỷ.
    [Theory]
    [InlineData(0, UpdateStep.Idle, UpdateFailure.None, 0)]
    [InlineData(2, UpdateStep.Cancelled, UpdateFailure.None, 0)]
    [InlineData(1, UpdateStep.Failed, UpdateFailure.Install, 1)]
    [InlineData(4, UpdateStep.Failed, UpdateFailure.Install, 1)]
    public void Setup_exit_code_decides_what_the_dialog_shows(int exitCode, UpdateStep step, UpdateFailure failure, int failedEvents)
    {
        var updates = new UpdateService(NullLogger<UpdateService>.Instance, new Release([], [], signWith: null));
        updates.UpdateFailed += (_, _) => _failedEvents++;

        updates.SetupEnded(exitCode);

        Assert.Equal(step, updates.Step);
        Assert.Equal(failure, updates.Failure);
        Assert.Equal(failedEvents, _failedEvents);
    }

    [Theory]
    [InlineData("download", typeof(HttpRequestException), UpdateFailure.Download)]
    [InlineData("download", typeof(IOException), UpdateFailure.Download)]
    [InlineData("download", typeof(TaskCanceledException), UpdateFailure.Download)] // tải đứng 30 giây
    [InlineData("download", typeof(InvalidDataException), UpdateFailure.Verify)]
    [InlineData("download", typeof(UpdateVerificationException), UpdateFailure.Verify)]
    [InlineData("release", typeof(InvalidDataException), UpdateFailure.Download)] // bản phát hành thiếu bộ cài
    [InlineData("start", typeof(InvalidOperationException), UpdateFailure.Start)]
    [InlineData("install", typeof(InvalidOperationException), UpdateFailure.Install)] // CN2c-3: Setup thoát với lỗi
    public void Failure_sentence_follows_the_stage(string stage, Type error, UpdateFailure expected)
    {
        var ex = error == typeof(UpdateVerificationException)
            ? new UpdateVerificationException("x")
            : (Exception)Activator.CreateInstance(error)!;
        Assert.Equal(expected, UpdateService.FailureOf(stage, ex));
    }

    [Fact]
    public void Every_failure_has_one_vietnamese_sentence()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "TsuFiles.App", "Assets", "i18n", "vi.json");
        using var vi = System.Text.Json.JsonDocument.Parse(File.ReadAllText(path));
        foreach (var failure in Enum.GetValues<UpdateFailure>())
        {
            var text = vi.RootElement.GetProperty(UpdateTexts.FailureKey(failure)).GetString()!;
            Assert.DoesNotContain('\n', text);
            Assert.EndsWith(".", text);
            Assert.Equal(1, text.Count(c => c == '.'));
        }
        Assert.Equal("Tải thủ công", vi.RootElement.GetProperty("update.manual_download").GetString());
    }

    [Fact]
    public void Manual_download_is_the_website_download_page() =>
        // HD-0220 (PRODUCT_POLICY 3.10): "Tải thủ công" mở trang tải về trên website, không mở trang Release GitHub.
        Assert.Equal("https://files.tsumind.com/download/", UpdateService.ManualDownloadUrl);

    private void AssertStopped(UpdateService updates, UpdateFailure failure)
    {
        Assert.Equal(UpdateStep.Failed, updates.Step);
        Assert.Equal(failure, updates.Failure);
        Assert.Equal(1, _failedEvents);
        Assert.Empty(_started); // không chạy trình cài đặt, không mở trình duyệt
        Assert.True(!Directory.Exists(_folder) || Directory.GetFiles(_folder).Length == 0, "không sót tệp tạm");
    }

    private UpdateService Windows(Release network, long size, string name = Setup,
        Func<string, bool, TsuFiles.Platform.Windows.AuthenticodeSigner?>? signerOf = null)
    {
        var updates = new UpdateService(NullLogger<UpdateService>.Instance, network)
        {
            InstallsItself = true,
            TargetPlatform = "win",
            WindowsUpdateFolder = _folder,
            UpdatePublicKey = Convert.ToBase64String(_key.ExportSubjectPublicKeyInfo()),
            ExpectedPublisher = null,
            // Mặc định như bản dựng từ mã nguồn không ký: chỉ kiểm chữ ký SHA256SUMS + SHA-256.
            OwnProgram = signerOf is null ? null : "TsuFiles.exe",
            SignerOf = signerOf ?? ((_, _) => null),
            StartProcess = psi =>
            {
                _started.Add(psi);
                return null;
            },
        };
        updates.UseRelease(new UpdateService.ReleaseFile(name, Base + name, size),
            new UpdateService.ReleaseFile(SumsName, Base + SumsName, 100));
        updates.UpdateFailed += (_, _) => _failedEvents++;
        return updates;
    }

    private static byte[] Sums(byte[] installer, string name = Setup, string? hash = null) =>
        Encoding.ASCII.GetBytes($"{hash ?? Convert.ToHexStringLower(SHA256.HashData(installer))}  {name}\n");

    /// <summary>
    /// A release on the fake network: "latest" answers 404 (the update keeps the release it has), the checksum file,
    /// its signature and the installer.
    /// </summary>
    private sealed class Release(byte[] installer, byte[] sums, ECDsa? signWith, bool stallAfterFirstChunk = false,
        HttpStatusCode installerStatus = HttpStatusCode.OK) : HttpMessageHandler
    {
        public int InstallerRequests { get; private set; }
        public HttpStatusCode InstallerStatus { get; set; } = installerStatus;
        public TaskCompletionSource FirstChunkSent { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = request.RequestUri!.ToString();
            if (url.EndsWith(SumsName, StringComparison.Ordinal))
                return Ok(new ByteArrayContent(sums));
            if (url.EndsWith(SumsName + ".sig", StringComparison.Ordinal))
                return signWith is null
                    ? Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound))
                    : Ok(new StringContent(Convert.ToBase64String(signWith.SignData(sums, HashAlgorithmName.SHA256)) + "\n"));
            if (url.EndsWith("-win-Setup.exe", StringComparison.Ordinal))
            {
                InstallerRequests++;
                if (InstallerStatus != HttpStatusCode.OK)
                    return Task.FromResult(new HttpResponseMessage(InstallerStatus));
                HttpContent content = stallAfterFirstChunk
                    ? new StreamContent(new StallingStream(installer, FirstChunkSent))
                    : new ByteArrayContent(installer);
                content.Headers.ContentLength = installer.Length;
                return Ok(content);
            }
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        }

        private static Task<HttpResponseMessage> Ok(HttpContent content) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
    }

    /// <summary>Sends the first 8 KB, then waits until the read is cancelled: a download in progress when Huỷ is pressed.</summary>
    private sealed class StallingStream(byte[] data, TaskCompletionSource firstChunkSent) : Stream
    {
        private bool _sent;

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (!_sent)
            {
                _sent = true;
                var n = Math.Min(8192, Math.Min(buffer.Length, data.Length));
                data.AsMemory(0, n).CopyTo(buffer);
                firstChunkSent.TrySetResult();
                return n;
            }
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return 0;
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
