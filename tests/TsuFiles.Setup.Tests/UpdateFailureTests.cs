// TsuFiles (Phase CN2c-3): bản cập nhật ngầm (/VERYSILENT) thất bại sau khi Setup đã đóng TsuFiles ⇒ bản cũ được mở lại và
// tự báo lỗi (dấu `.update-failed`). Mọi thứ trong thư mục tạm, như InstallerTests.

extern alias app;
using Microsoft.Extensions.Logging.Abstractions;
using TsuFiles.Setup.Installation;
using TsuFiles.Setup.Platform;
using CommandLine = app::TsuFiles.App.Services.CommandLine;
using UpdateFailure = app::TsuFiles.App.Services.UpdateFailure;
using UpdateService = app::TsuFiles.App.Services.UpdateService;
using UpdateStep = app::TsuFiles.App.Services.UpdateStep;

namespace TsuFiles.Setup.Tests;

public class UpdateFailureTests
{
    [Fact]
    public void A_failed_update_reopens_the_version_kept_in_the_tray()
    {
        using var bench = new SetupBench();
        Assert.True(bench.Install().Succeeded);
        File.WriteAllText(Path.Combine(bench.AppFolder, "TsuFiles.exe"), "Filee 3");
        bench.MakeSetup("3.0.0");
        File.Delete(Path.Combine(bench.Paths.VendorStartMenu(InstallScope.Machine), SetupNames.ShortcutName));
        bench.System.OnCreateShortcut = _ => throw new IOException("Access denied (test)");

        var result = bench.Install(previous: PreviousInstall.Find(bench.Registry, InstallScope.Machine)!);

        Assert.False(result.Succeeded);
        Assert.True(result.RolledBack);
        Assert.Contains("run TsuFiles.exe --quit", bench.System.Calls);
        var reopen = Assert.IsType<LaunchRequest>(result.Reopen);
        Assert.Equal(Path.Combine(bench.InstallFolder, "TsuFiles.exe"), reopen.Executable);
        Assert.Equal("Filee 2", File.ReadAllText(reopen.Executable)); // bản cũ, không phải bản hỏng
        var options = CommandLine.Parse(reopen.Arguments.Split(' '));
        Assert.True(options.Background);
        Assert.False(options.WhatsNew);
    }

    [Fact]
    public void A_damaged_update_leaves_the_running_tsufiles_alone()
    {
        using var bench = new SetupBench();
        Assert.True(bench.Install().Succeeded);
        bench.System.Calls.Clear();
        bench.MakeSetup("3.0.0");
        long offset;
        using (var payload = TsuFiles.Setup.Payload.SetupPayload.Open(bench.SetupExe)!)
            offset = payload.Offset;
        var bytes = File.ReadAllBytes(bench.SetupExe);
        bytes[offset + 3] ^= 0x55;
        File.WriteAllBytes(bench.SetupExe, bytes);

        var result = bench.Install(previous: PreviousInstall.Find(bench.Registry, InstallScope.Machine)!);

        // Gói hỏng bị chặn trước khi đóng TsuFiles: bản đang chạy tự nhận mã thoát của Setup (UpdateService.SetupEnded).
        Assert.False(result.Succeeded);
        Assert.Null(result.Reopen);
        Assert.DoesNotContain(bench.System.Calls, c => c.Contains("--quit", StringComparison.Ordinal));
    }

    [Fact]
    public void A_failed_fresh_install_has_nothing_to_reopen()
    {
        using var bench = new SetupBench();
        bench.System.OnCreateShortcut = _ => throw new IOException("Access denied (test)");

        var result = bench.Install();

        Assert.False(result.Succeeded);
        Assert.Null(result.Reopen);
    }

    [Fact]
    public void The_marker_is_what_the_version_kept_reads()
    {
        using var temp = new TempFolder();
        var paths = SetupPaths.Sandbox(temp.Sub("pc"));
        var folder = UpdateFailureMarker.FolderFor(paths, overrideFolder: null);
        var logFile = Path.Combine(paths.Temp, "TsuFiles-Setup-20261208-120000.log");
        var log = new SetupLog(null);

        var marker = UpdateFailureMarker.Write(folder, logFile, log);

        Assert.Equal(Path.Combine(paths.SettingsFolder, UpdateFailureMarker.FileName), marker);
        Assert.False(File.Exists(marker + ".tmp"));
        Assert.Equal(logFile, File.ReadAllText(marker!).Trim()); // một dòng, như nhánh Linux
        var updates = new UpdateService(NullLogger<UpdateService>.Instance);
        Assert.True(updates.CheckPendingFailure(folder));
        Assert.Equal(UpdateStep.Failed, updates.Step);
        Assert.Equal(UpdateFailure.Install, updates.Failure);
        Assert.False(File.Exists(marker)); // báo một lần
    }

    [Fact]
    public void The_marker_goes_where_the_version_kept_keeps_its_data()
    {
        using var temp = new TempFolder();
        var paths = SetupPaths.Sandbox(temp.Sub("pc"));

        // 2.4.1 chưa chép dữ liệu sang chỗ mới: nó đọc chỗ cũ.
        Directory.CreateDirectory(paths.LegacySettingsFolder);
        Assert.Equal(paths.LegacySettingsFolder, UpdateFailureMarker.FolderFor(paths, null));
        Directory.CreateDirectory(paths.SettingsFolder);
        Assert.Equal(paths.SettingsFolder, UpdateFailureMarker.FolderFor(paths, null));
        // TSUFILES_DATA_DIR thắng.
        var custom = temp.Sub("custom");
        Assert.Equal(custom, UpdateFailureMarker.FolderFor(paths, custom));
    }

    [Fact]
    public void A_marker_that_cannot_be_written_is_only_logged()
    {
        using var temp = new TempFolder();
        var notAFolder = temp.Write("data", "a file where the data folder should be");
        var log = new SetupLog(null);

        Assert.Null(UpdateFailureMarker.Write(notAFolder, @"C:\x.log", log));
        Assert.Contains(log.Lines, l => l.Contains("Could not write", StringComparison.Ordinal));
    }
}
