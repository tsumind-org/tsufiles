// Phase CN2c-4 (APP_INTEGRITY.md 2.7): bản cài qua winget/Scoop cập nhật bằng trình quản lý gói, không tự tải bộ cài,
// không ghi đè. Tiến trình thật (winget, PowerShell) được thay bằng hàm giả; mọi tệp nằm trong thư mục tạm của test.

using System.ComponentModel;
using System.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using TsuFiles.App.Services;
using TsuFiles.Core.Updates;

namespace TsuFiles.App.Tests;

public sealed class UpdatePackageManagerTests : IDisposable
{
    private static readonly PackageManagerInstall Winget =
        new(PackageManager.Winget, "tsumind.TsuFiles", false, @"C:\WinGet\Packages\tsumind.TsuFiles_Microsoft.Winget.Source_8wekyb3d8bbwe");
    private static readonly PackageManagerInstall Scoop = new(PackageManager.Scoop, "tsufiles", false, @"C:\scoop\apps\tsufiles\current");

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "tsufiles-cn2c4-" + Guid.NewGuid().ToString("N"));
    private readonly List<ProcessStartInfo> _started = [];
    private readonly List<(string File, IReadOnlyList<string> Arguments)> _ran = [];
    private int _shutdowns;
    private int _failedEvents;

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task Winget_with_a_new_version_hands_over_and_closes()
    {
        var asked = 0;
        var updates = Create(Winget, wingetExit: 0, before: () => { asked++; return Task.FromResult(true); });

        await updates.UpdateAsync(TestContext.Current.CancellationToken);

        var (file, arguments) = Assert.Single(_ran);
        Assert.Equal("winget", file);
        Assert.Equal(PackageManagerInstall.WingetCheckArguments("tsumind.TsuFiles"), arguments);
        Assert.Equal(1, asked);
        var psi = Assert.Single(_started);
        Assert.EndsWith("powershell.exe", psi.FileName, StringComparison.OrdinalIgnoreCase);
        Assert.False(psi.UseShellExecute);
        Assert.True(psi.CreateNoWindow);
        Assert.Equal("Winget", psi.Environment["TSUFILES_UPDATE_MANAGER"]);
        Assert.Equal("tsumind.TsuFiles", psi.Environment["TSUFILES_UPDATE_PACKAGE"]);
        Assert.EndsWith("TsuFiles.exe", psi.Environment["TSUFILES_UPDATE_APP"]);
        Assert.Equal(Path.Combine(_folder, "marker"), psi.Environment["TSUFILES_UPDATE_MARKER"]);
        Assert.Equal(1, _shutdowns);
        Assert.Equal(UpdateStep.Installing, updates.Step);
        Assert.Equal(0, _failedEvents);
    }

    // "đang chờ kho winget": TsuFiles không đóng, câu lỗi riêng + Thử lại.
    [Fact]
    public async Task Winget_without_the_new_version_waits_for_the_repository()
    {
        var updates = Create(Winget, wingetExit: PackageManagerInstall.WingetNoPackageFound);

        await updates.UpdateAsync(TestContext.Current.CancellationToken);

        Assert.Equal(UpdateStep.Failed, updates.Step);
        Assert.Equal(UpdateFailure.Pending, updates.Failure);
        Assert.Empty(_started);
        Assert.Equal(0, _shutdowns);
        Assert.Equal(1, _failedEvents);
    }

    [Fact]
    public async Task Missing_winget_is_a_start_failure()
    {
        var updates = Create(Winget, wingetError: new Win32Exception(2));

        await updates.UpdateAsync(TestContext.Current.CancellationToken);

        Assert.Equal(UpdateFailure.Start, updates.Failure);
        Assert.Empty(_started);
        Assert.Equal(0, _shutdowns);
    }

    [Fact]
    public async Task Scoop_skips_the_check_and_passes_the_global_switch()
    {
        var updates = Create(Scoop with { Global = true });

        await updates.UpdateAsync(TestContext.Current.CancellationToken);

        Assert.Empty(_ran);
        var psi = Assert.Single(_started);
        Assert.Equal("Scoop", psi.Environment["TSUFILES_UPDATE_MANAGER"]);
        Assert.Equal("tsufiles", psi.Environment["TSUFILES_UPDATE_PACKAGE"]);
        Assert.Equal("1", psi.Environment["TSUFILES_UPDATE_GLOBAL"]);
        Assert.Equal(1, _shutdowns);
    }

    // Người dùng chọn tiếp tục làm việc ở hộp hỏi lưu ⇒ không gì chạy, TsuFiles không đóng.
    [Fact]
    public async Task Keeping_on_working_starts_nothing()
    {
        var updates = Create(Scoop, before: () => Task.FromResult(false));

        await updates.UpdateAsync(TestContext.Current.CancellationToken);

        Assert.Equal(UpdateStep.Idle, updates.Step);
        Assert.Empty(_started);
        Assert.Equal(0, _shutdowns);
    }

    [Fact]
    public async Task PowerShell_that_cannot_start_is_a_start_failure()
    {
        var updates = Create(Scoop, startError: new Win32Exception(2));

        await updates.UpdateAsync(TestContext.Current.CancellationToken);

        Assert.Equal(UpdateStep.Failed, updates.Step);
        Assert.Equal(UpdateFailure.Start, updates.Failure);
        Assert.Equal(0, _shutdowns);
    }

    // Dấu do PowerShell để lại (winget báo chưa có bản áp dụng) ⇒ bản cũ hiện câu "đang chờ kho".
    [Fact]
    public void Pending_marker_reads_as_pending()
    {
        Directory.CreateDirectory(_folder);
        var marker = Path.Combine(_folder, "marker");
        File.WriteAllText(marker, "\uFEFF" + UpdateService.PendingMarker + "\n");
        var updates = Create(Winget);

        Assert.True(updates.CheckPendingFailure());

        Assert.Equal(UpdateFailure.Pending, updates.Failure);
        Assert.Null(updates.LastFailureLogPath);
        Assert.False(File.Exists(marker));
    }

    [Fact]
    public void Log_marker_reads_as_an_install_failure()
    {
        Directory.CreateDirectory(_folder);
        var marker = Path.Combine(_folder, "marker");
        var log = Path.Combine(_folder, "package-manager.log");
        File.WriteAllText(log, "scoop: hash check failed");
        File.WriteAllText(marker, log + "\n");
        var updates = Create(Scoop);

        Assert.True(updates.CheckPendingFailure());

        Assert.Equal(UpdateFailure.Install, updates.Failure);
        Assert.Equal(log, updates.LastFailureLogPath);
    }

    // Giá trị chỉ đi qua biến môi trường: câu lệnh PowerShell cố định, không chứa mã gói hay đường dẫn.
    [Fact]
    public void Script_takes_its_values_from_the_environment_only()
    {
        var odd = Scoop with { PackageId = "x'; Remove-Item C:\\ -Recurse; '" };
        var psi = UpdateService.PackageUpdateStartInfo(odd, 42, @"C:\a b\TsuFiles.exe", "2.5.0", @"C:\d\.update-failed", @"C:\t\p.log");

        var encoded = psi.ArgumentList[psi.ArgumentList.IndexOf("-EncodedCommand") + 1];
        var script = System.Text.Encoding.Unicode.GetString(Convert.FromBase64String(encoded));
        Assert.Equal(UpdateService.PackageUpdateScript, script);
        Assert.DoesNotContain(psi.ArgumentList, a => a.Contains("Remove-Item", StringComparison.Ordinal));
        Assert.Equal("42", psi.Environment["TSUFILES_UPDATE_PID"]);
        Assert.Equal("2.5.0", psi.Environment["TSUFILES_UPDATE_FROM"]);
        Assert.Contains("-1978335189", script); // 0x8A15002B
        Assert.Equal(unchecked((int)0x8A15002B), UpdateService.WingetUpdateNotApplicable);
    }

    [Fact]
    public void Version_with_other_characters_is_not_passed_on()
    {
        var psi = UpdateService.PackageUpdateStartInfo(Scoop, 1, "a", "2.5.0-vn.1", "m", "l");

        Assert.Equal("", psi.Environment["TSUFILES_UPDATE_FROM"]);
    }

    private UpdateService Create(PackageManagerInstall package, int wingetExit = 0, Exception? wingetError = null,
        Exception? startError = null, Func<Task<bool>>? before = null)
    {
        var updates = new UpdateService(NullLogger<UpdateService>.Instance)
        {
            Package = package,
            InstallsItself = false,
            TargetPlatform = "win",
            WindowsUpdateFolder = _folder,
            FailureMarkerPathOverride = Path.Combine(_folder, "marker"),
            RunHiddenAsync = (file, arguments, _) =>
            {
                _ran.Add((file, arguments));
                return wingetError is null ? Task.FromResult(wingetExit) : Task.FromException<int>(wingetError);
            },
            StartProcess = psi =>
            {
                if (startError is not null)
                    throw startError;
                _started.Add(psi);
                return null;
            },
            RequestApplicationShutdown = () => _shutdowns++,
            BeforeInstall = before,
        };
        updates.UpdateFailed += (_, _) => _failedEvents++;
        return updates;
    }
}
