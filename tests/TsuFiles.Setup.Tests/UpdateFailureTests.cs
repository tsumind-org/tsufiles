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
    /// <summary>2.0.0 cài sẵn; bản 3.0.0 hỏng ở bước lối tắt Start menu (sau khi đã đổi tệp) ⇒ lùi.</summary>
    private static SetupBench FailingUpdate(bool appRunning = true, bool quits = true)
    {
        var bench = new SetupBench();
        Assert.True(bench.Install().Succeeded);
        bench.System.Calls.Clear();
        File.WriteAllText(Path.Combine(bench.AppFolder, "TsuFiles.exe"), "TsuFiles 3");
        bench.MakeSetup("3.0.0");
        File.Delete(Path.Combine(bench.Paths.VendorStartMenu(InstallScope.Machine), SetupNames.ShortcutName));
        bench.System.OnCreateShortcut = _ => throw new IOException("Access denied (test)");
        if (appRunning)
            bench.System.Running.Add(new RunningProgram(4242, Path.Combine(bench.InstallFolder, SetupNames.AppExe)));
        bench.System.Run = (_, arguments) =>
        {
            if (quits && arguments == "--quit")
                bench.System.Running.Clear();
            return 0;
        };
        return bench;
    }

    private static InstallResult Update(SetupBench bench, bool forceClose = true) =>
        bench.Install(bench.Choices() with { ForceClose = forceClose }, PreviousInstall.Find(bench.Registry, InstallScope.Machine)!);

    [Fact]
    public void A_failed_update_reopens_the_version_kept_in_the_tray()
    {
        using var bench = FailingUpdate();

        var result = Update(bench);

        Assert.False(result.Succeeded);
        Assert.True(result.RolledBack);
        Assert.True(result.ClosedApp);
        Assert.Contains("run-as-user TsuFiles.exe --quit", bench.System.Calls); // quyền quản trị thì ống lệnh từ chối (REL1 R4)
        var reopen = Assert.IsType<LaunchRequest>(result.Reopen);
        Assert.Equal(Path.Combine(bench.InstallFolder, "TsuFiles.exe"), reopen.Executable);
        Assert.Equal("TsuFiles 2", File.ReadAllText(reopen.Executable)); // bản cũ, không phải bản hỏng
        var options = CommandLine.Parse(reopen.Arguments.Split(' '));
        Assert.True(options.Background);
        Assert.False(options.WhatsNew);
    }

    [Fact]
    public void A_tsufiles_that_was_not_running_stays_closed()
    {
        // Vd. winget/Scoop nâng cấp ngầm khi app đang tắt: không tự bật app kèm hộp lỗi.
        using var bench = FailingUpdate(appRunning: false);

        var result = Update(bench);

        Assert.False(result.Succeeded);
        Assert.False(result.ClosedApp);
        Assert.Null(result.Reopen);
        Assert.Equal((false, null), FailedUpdate.Plan(result, silent: true, canShowMessages: false));
    }

    [Fact]
    public void A_tsufiles_left_running_is_not_reopened()
    {
        // /NOCLOSEAPPLICATIONS và app không thoát: nó vẫn chạy, tự nhận mã thoát của Setup.
        using var bench = FailingUpdate(quits: false);

        var result = Update(bench, forceClose: false);

        Assert.False(result.ClosedApp);
        Assert.Null(result.Reopen);
    }

    [Fact]
    public void An_error_right_after_quit_still_reopens_tsufiles()
    {
        using var bench = FailingUpdate();
        bench.System.Run = (_, arguments) =>
        {
            bench.System.Running.Clear(); // app đã thoát
            throw new IOException("Waiting failed (test)");
        };

        var result = Update(bench);

        Assert.False(result.Succeeded);
        Assert.True(result.ClosedApp);
        Assert.NotNull(result.Reopen);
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

    [Theory]
    [InlineData(true, false, true, true)] // cập nhật trong app: /VERYSILENT /SUPPRESSMSGBOXES
    [InlineData(true, true, false, true)] // /VERYSILENT, /SILENT: hộp lỗi đã báo, chỉ mở lại
    [InlineData(false, false, false, false)] // trình hướng dẫn: trang lỗi đã báo, người dùng tự chọn
    public void What_setup_does_after_a_failed_update(bool silent, bool canShowMessages, bool marker, bool reopens)
    {
        var kept = new LaunchRequest(@"C:\Programs\TsuMIND\TsuFiles\TsuFiles.exe", Installer.ReopenArguments);
        var failed = new InstallResult(null, [], new IOException("x"), RolledBack: true, Reopen: kept, ClosedApp: true);

        var (leaveMarker, reopen) = FailedUpdate.Plan(failed, silent, canShowMessages);

        Assert.Equal(marker, leaveMarker);
        Assert.Equal(reopens ? kept : null, reopen);
    }

    [Fact]
    public void A_lost_program_still_gets_the_marker()
    {
        // Lùi không trả lại được TsuFiles.exe: không mở được gì, nhưng lần chạy sau vẫn biết cập nhật đã hỏng.
        var failed = new InstallResult(null, [], new IOException("x"), RolledBack: true, Reopen: null, ClosedApp: true);
        Assert.Equal((true, null), FailedUpdate.Plan(failed, silent: true, canShowMessages: false));
        Assert.Equal((false, null), FailedUpdate.Plan(new InstallResult(null, []), silent: true, canShowMessages: false));
        Assert.Equal((false, null), FailedUpdate.Plan(null, silent: true, canShowMessages: false));
    }

    [Theory]
    [InlineData(SetupNames.AppExe)]
    [InlineData(SetupNames.LegacyAppExe)] // 2.4.0-vn.* cài cho mọi người dùng, giữ lại sau lần cập nhật hỏng
    public void The_elevated_setup_hands_the_failure_to_the_one_that_started_it(string program)
    {
        using var temp = new TempFolder();
        var exe = temp.Write(program, "TsuFiles 2");
        var lines = FailedUpdate.LaunchFileLines(new LaunchRequest(exe, Installer.ReopenArguments), updateFailed: true);

        var (launch, updateFailed) = FailedUpdate.ReadLaunchFile(lines);

        Assert.True(updateFailed);
        Assert.Equal(new LaunchRequest(exe, "--background"), launch);
        // Không mở gì (/NOLAUNCH hoặc bản cũ mất) mà vẫn ghi dấu.
        Assert.Equal((null, true), FailedUpdate.ReadLaunchFile(FailedUpdate.LaunchFileLines(null, updateFailed: true)));
        // Cài đặt thành công: như trước, không cờ.
        Assert.False(FailedUpdate.ReadLaunchFile(FailedUpdate.LaunchFileLines(new LaunchRequest(exe, "--whats-new"), false)).UpdateFailed);
    }

    [Fact]
    public void The_launch_file_starts_only_tsufiles()
    {
        using var temp = new TempFolder();
        var other = temp.Write("cmd.exe", "x");
        Assert.Null(FailedUpdate.ReadLaunchFile([other, "/c whoami", "update-failed"]).Launch);
        Assert.Null(FailedUpdate.ReadLaunchFile([SetupNames.AppExe, ""]).Launch); // đường tương đối
        Assert.Null(FailedUpdate.ReadLaunchFile([temp.Sub("missing", SetupNames.AppExe), ""]).Launch);
        Assert.False(FailedUpdate.ReadLaunchFile([other, "", "update-failed "]).UpdateFailed);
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
