// TsuFiles (HD-0214, APP_INTEGRITY.md 2.7.2): cập nhật một chạm xong thì app TỰ MỞ LẠI đúng một lần (khay + "Có gì mới", màn hình đang
// dùng do UpdateResume khôi phục), chỉ khi chính updater của app chạy Setup. Mọi thứ trong thư mục tạm, như InstallerTests.

extern alias app;
using TsuFiles.Setup.Installation;
using TsuFiles.Setup.Platform;
using CommandLine = app::TsuFiles.App.Services.CommandLine;

namespace TsuFiles.Setup.Tests;

public class UpdateRelaunchTests
{
    /// <summary>2.0.0 cài sẵn, bản 3.0.0 cài đè (đang chạy hay không).</summary>
    private static InstallResult Update(SetupBench bench, bool appRunning)
    {
        Assert.True(bench.Install().Succeeded);
        File.WriteAllText(Path.Combine(bench.AppFolder, "TsuFiles.exe"), "TsuFiles 3");
        bench.MakeSetup("3.0.0");
        if (appRunning)
            bench.System.Running.Add(new RunningProgram(4242, Path.Combine(bench.InstallFolder, SetupNames.AppExe)));
        bench.System.Run = (_, arguments) =>
        {
            if (arguments == "--quit")
                bench.System.Running.Clear();
            return 0;
        };
        var result = bench.Install(bench.Choices(), PreviousInstall.Find(bench.Registry, InstallScope.Machine)!);
        Assert.True(result.Succeeded);
        return result;
    }

    [Fact]
    public void The_apps_own_updater_asks_setup_to_start_tsufiles_again()
    {
        // = UpdateService.InstallerArguments (internal; UpdateServiceTests khoá đúng chuỗi này).
        var options = SetupOptions.Parse(["/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/RELAUNCH"]);

        Assert.True(options.Relaunch);
        Assert.Equal(SetupUi.VerySilent, options.Ui);
        Assert.False(options.NoLaunch);
        Assert.Empty(options.Unknown);
        Assert.False(SetupOptions.Parse(["/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART"]).Relaunch); // winget, Scoop
    }

    [Fact]
    public void After_the_apps_own_update_the_new_version_starts_once_in_the_tray_with_whats_new()
    {
        using var bench = new SetupBench();

        var result = Update(bench, appRunning: true);
        var launch = UpdateRelaunch.Plan(result, silent: true, relaunchRequested: true);

        Assert.True(result.Update);
        Assert.True(result.ClosedApp);
        var start = Assert.IsType<LaunchRequest>(launch);
        Assert.Equal(Path.Combine(bench.InstallFolder, SetupNames.AppExe), start.Executable);
        Assert.Equal("TsuFiles 3", File.ReadAllText(start.Executable)); // bản mới
        var options = CommandLine.Parse(start.Arguments.Split(' '));
        Assert.True(options.Background);
        Assert.True(options.WhatsNew);
        Assert.Equal("2.0.0", options.UpdatedFrom);
    }

    [Fact]
    public void An_updater_without_the_switch_still_gets_tsufiles_back_when_it_was_running()
    {
        // Updater của bản N-1 (26.12.1401 trở về trước) chưa biết /RELAUNCH: app đang chạy bị đóng ⇒ vẫn mở lại.
        using var bench = new SetupBench();

        var result = Update(bench, appRunning: true);

        Assert.NotNull(UpdateRelaunch.Plan(result, silent: true, relaunchRequested: false));
    }

    [Fact]
    public void A_silent_update_by_a_package_manager_leaves_a_closed_tsufiles_closed()
    {
        // winget/Scoop/người dùng tự chạy Setup ngầm khi app đang tắt (mục 2.7.2 điểm 3).
        using var bench = new SetupBench();

        var result = Update(bench, appRunning: false);

        Assert.True(result.Update);
        Assert.False(result.ClosedApp);
        Assert.Null(UpdateRelaunch.Plan(result, silent: true, relaunchRequested: false));
        Assert.NotNull(UpdateRelaunch.Plan(result, silent: true, relaunchRequested: true));
    }

    [Fact]
    public void Fresh_installs_failures_and_the_wizard_keep_their_own_launch()
    {
        var launch = new LaunchRequest(@"C:\Users\u\AppData\Local\Programs\TsuMIND\TsuFiles\TsuFiles.exe", "--background --whats-new");
        var fresh = new InstallResult(launch, []);
        Assert.Same(launch, UpdateRelaunch.Plan(fresh, silent: true, relaunchRequested: false));
        Assert.Same(launch, UpdateRelaunch.Plan(new InstallResult(launch, [], Update: true), silent: false, relaunchRequested: false));
        Assert.Null(UpdateRelaunch.Plan(new InstallResult(null, [], new IOException("x"), Update: true), silent: true, relaunchRequested: true));
        Assert.Null(UpdateRelaunch.Plan(null, silent: true, relaunchRequested: true));
    }
}
