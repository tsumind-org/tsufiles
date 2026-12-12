// Phase REL1 R2 - test cổng phát hành "bản cũ thấy yêu cầu cập nhật" (APP_INTEGRITY.md mục 6, 8.1): chạy cổng với phiên bản
// giả lập thấp hơn trên bản kê thử có chữ ký ⇒ modal khoá hiện, đúng hai nút nguyên văn, không che màn hình, X chỉ ẩn vào khay.

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using TsuFiles.App.Services;
using TsuFiles.App.ViewModels;
using TsuFiles.Core.Localization;
using TsuFiles.Core.Platform;
using TsuFiles.Core.Settings;
using TsuFiles.Core.Updates;
using TsuFiles.Tests.Shared;

namespace TsuFiles.App.Tests;

public sealed class VersionGateModalTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 10, 0, 0, TimeSpan.Zero);

    private static (ForcedUpdateService Gate, string Directory) Make(string latest, string current, Func<bool>? busy = null)
    {
        TestServices.EnsureInitialized("vi");
        var directory = System.IO.Directory.CreateTempSubdirectory("tsufiles-gate-").FullName;
        var store = new UserDataStore(directory);
        store.Load();
        var signer = new TestManifestSigner();
        var json = TestManifestSigner.Manifest(Now.AddHours(-1), ForcedUpdateService.Channel,
            "{\"latest\":\"" + latest + "\",\"url\":\"https://github.com/tsumind-org/tsufiles/releases/latest\"}");
        var gate = new ForcedUpdateService(store, new UpdateService(NullLogger<UpdateService>.Instance), AppHost.Get<ILocalizer>(),
            NullLogger<ForcedUpdateService>.Instance, new FixedSource(() => signer.Document(json)), signer.Keys, current, () => Now);
        if (busy is not null)
            gate.IsBusy = busy;
        return (gate, directory);
    }

    [AvaloniaFact]
    public async Task An_older_build_sees_the_lock_modal_with_the_two_standard_buttons()
    {
        var (gate, directory) = Make(latest: "26.12.1501", current: "26.12.0101");
        var stopped = false;
        gate.StopBackgroundServices = () => stopped = true;
        try
        {
            var decision = await gate.CheckAsync(TestContext.Current.CancellationToken);
            Assert.True(decision!.IsLocked);
            Assert.True(gate.IsBlocked);
            Assert.True(stopped);
            var dialog = Assert.IsType<Window>(gate.Dialog);
            Assert.True(dialog.IsVisible);
            Assert.False(dialog.Topmost); // không che phần mềm khác
            Assert.NotEqual(WindowState.Maximized, dialog.WindowState);
            Assert.True(dialog.CanMinimize);
            Assert.Equal("Cần cập nhật ứng dụng", dialog.Title);
            var texts = dialog.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text).ToList();
            Assert.Contains("Đã có phiên bản 26.12.1501. Để bảo vệ an toàn cho bạn và hệ thống, phiên bản 26.12.0101 không còn được sử dụng. "
                            + "Vui lòng cập nhật lên phiên bản mới nhất.", texts);
            var visible = dialog.GetLogicalDescendants().OfType<Button>().Where(b => b.IsVisible).Select(b => b.Content as string).ToList();
            Assert.Equal(["Xuất dữ liệu", "Cập nhật ngay"], visible);

            dialog.Close();
            Assert.False(dialog.IsVisible); // nút X / Alt+F4 chỉ ẩn vào khay, không giữ người dùng lại
            Assert.True(gate.IsBlocked);

            // Khay "Mở", lệnh từ lần chạy thứ hai: chỉ đưa modal lên, không mở cửa sổ khác.
            Assert.True(gate.ActivateIfBlocked());
            Assert.True(dialog.IsVisible);

            dialog.WindowState = WindowState.Minimized;
            Assert.True(gate.ActivateIfBlocked());
            Assert.Equal(WindowState.Normal, dialog.WindowState);
        }
        finally
        {
            gate.Dialog?.Close();
            System.IO.Directory.Delete(directory, true);
        }
    }

    // REL1 R4 (Windows thật): thẻ "Đã có bản mới" với nút "Để sau" từng bật lên cạnh modal khoá.
    [AvaloniaTheory]
    [InlineData("26.12.1501", false)]
    [InlineData("26.12.0101", true)]
    public async Task No_update_card_opens_beside_the_lock_modal(string latest, bool shown)
    {
        var (gate, directory) = Make(latest, current: "26.12.0101");
        using var provider = new ServiceCollection()
            .AddSingleton(gate)
            .AddSingleton(new UpdateService(NullLogger<UpdateService>.Instance))
            .BuildServiceProvider();
        var windows = new WindowService(AppHost.Get<ILocalizer>(), provider, AppHost.Get<MemoryTrimmer>());
        try
        {
            await gate.CheckAsync(TestContext.Current.CancellationToken);
            Assert.Equal(!shown, gate.Dialog is not null);
            windows.ShowUpdateNotice("26.12.1501");
            Assert.Equal(shown, windows.UpdateNotice is not null);
        }
        finally
        {
            windows.UpdateNotice?.Close();
            gate.Dialog?.Close();
            System.IO.Directory.Delete(directory, true);
        }
    }

    // REL1 R4 (Windows thật): "--convert" từ Explorer tới sau khi khoá từng mở vòng chọn nổi trên modal khoá - dùng được app khi khoá.
    [AvaloniaTheory]
    [InlineData("26.12.1501", false)]
    [InlineData("26.12.0101", true)]
    public async Task No_donut_opens_beside_the_lock_modal(string latest, bool shown)
    {
        var (gate, directory) = Make(latest, current: "26.12.0101");
        using var provider = new ServiceCollection().AddSingleton(gate).BuildServiceProvider();
        var windows = new WindowService(AppHost.Get<ILocalizer>(), provider, AppHost.Get<MemoryTrimmer>());
        var hooks = new TriggerServiceLifecycleTests.DelayedProvider();
        hooks.AllowExit.Set();
        using var triggers = TriggerServiceLifecycleTests.Create(hooks, () => { });
        var radial = new RadialController(AppHost.Get<RadialViewModel>(), AppHost.Get<ConversionService>(), windows,
            AppHost.Get<UserDataStore>(), AppHost.Get<IPlatformServices>(), triggers, NullLogger<RadialController>.Instance);
        var file = System.IO.Path.Combine(directory, "photo.jpg");
        System.IO.File.WriteAllBytes(file, [0xFF, 0xD8, 0xFF]);
        try
        {
            await gate.CheckAsync(TestContext.Current.CancellationToken);
            Assert.Equal(!shown, gate.Dialog is not null);
            radial.ShowForFiles(400, 400, [file], forAnotherProcess: true);
            Assert.Equal(shown, radial.IsVisible);
            Assert.Equal(shown, radial.Window?.IsVisible == true);
            radial.Close(animate: false);
            radial.ShowForDrag(400, 400);
            Assert.Equal(shown, radial.IsVisible);
            if (!shown)
                Assert.True(gate.Dialog!.IsVisible);
        }
        finally
        {
            radial.Close(animate: false);
            radial.Window?.Close();
            gate.Dialog?.Close();
            System.IO.Directory.Delete(directory, true);
        }
    }

    // APP_INTEGRITY 2.7 (f) nối với cổng thật: bản kê có chữ ký khoá ⇒ updater chỉ nhận đúng `latest`; không khoá ⇒ không ràng buộc.
    [AvaloniaTheory]
    [InlineData("26.12.1501", "26.12.1501")]
    [InlineData("26.12.0101", null)]
    public async Task The_updater_takes_only_the_version_the_signed_manifest_names(string latest, string? expected)
    {
        TestServices.EnsureInitialized("vi");
        var directory = System.IO.Directory.CreateTempSubdirectory("tsufiles-gate-").FullName;
        var store = new UserDataStore(directory);
        store.Load();
        var signer = new TestManifestSigner();
        var json = TestManifestSigner.Manifest(Now.AddHours(-1), ForcedUpdateService.Channel,
            "{\"latest\":\"" + latest + "\",\"url\":\"https://github.com/tsumind-org/tsufiles/releases/latest\"}");
        var updates = new UpdateService(NullLogger<UpdateService>.Instance);
        var gate = new ForcedUpdateService(store, updates, AppHost.Get<ILocalizer>(), NullLogger<ForcedUpdateService>.Instance,
            new FixedSource(() => signer.Document(json)), signer.Keys, "26.12.0101", () => Now);
        try
        {
            Assert.Null(updates.SignedLatest!());
            await gate.CheckAsync(TestContext.Current.CancellationToken);
            Assert.Equal(expected, updates.SignedLatest!());

            // Khoá ở X rồi bản kê nâng lên Y giữa phiên (lịch đã thôi kiểm): đọc lại trước khi cập nhật ⇒ updater nhận Y.
            if (expected is not null)
            {
                json = TestManifestSigner.Manifest(Now.AddHours(-1), ForcedUpdateService.Channel,
                    "{\"latest\":\"26.12.2001\",\"url\":\"https://github.com/tsumind-org/tsufiles/releases/latest\"}");
                Assert.Null(await gate.CheckAsync(TestContext.Current.CancellationToken));
                Assert.Equal(expected, updates.SignedLatest!());
                await gate.RefreshSignedLatestAsync(TestContext.Current.CancellationToken);
                Assert.Equal("26.12.2001", updates.SignedLatest!());
            }
        }
        finally
        {
            gate.Dialog?.Close();
            System.IO.Directory.Delete(directory, true);
        }
    }

    // Huy hiệu (2.6) nối với cổng thật: Start ⇒ lượt kiểm đổi mức, và modal vẫn hiện.
    [AvaloniaTheory]
    [InlineData("26.12.1501", BadgeLevel.Warning)]
    [InlineData("26.12.0101", BadgeLevel.None)]
    public async Task The_badge_follows_the_gate_once_started(string latest, BadgeLevel expected)
    {
        var (gate, directory) = Make(latest, current: "26.12.0101");
        var badge = new UpdateBadgeService(NullLogger<UpdateBadgeService>.Instance);
        badge.Start(Avalonia.Application.Current!, gate);
        try
        {
            await gate.CheckAsync(TestContext.Current.CancellationToken);
            Assert.Equal(expected, badge.Level);
            Assert.Equal(expected != BadgeLevel.None, gate.Dialog is not null);
        }
        finally
        {
            gate.Dialog?.Close();
            System.IO.Directory.Delete(directory, true);
        }
    }

    [AvaloniaFact]
    public async Task A_failing_listener_does_not_stop_the_lock()
    {
        var (gate, directory) = Make(latest: "26.12.1501", current: "26.12.0101");
        gate.Checked += (_, _) => throw new InvalidOperationException("huy hiệu hỏng");
        try
        {
            await gate.CheckAsync(TestContext.Current.CancellationToken);
            Assert.NotNull(gate.Dialog);
        }
        finally
        {
            gate.Dialog?.Close();
            System.IO.Directory.Delete(directory, true);
        }
    }

    [AvaloniaFact]
    public async Task The_current_build_sees_nothing()
    {
        var (gate, directory) = Make(latest: "26.12.0101", current: "26.12.0101");
        try
        {
            var decision = await gate.CheckAsync(TestContext.Current.CancellationToken);
            Assert.Equal(GateStatus.Ok, decision!.Status);
            Assert.False(gate.IsBlocked);
            Assert.Null(gate.Dialog);
            Assert.False(gate.ActivateIfBlocked());
        }
        finally
        {
            System.IO.Directory.Delete(directory, true);
        }
    }

    [AvaloniaFact]
    public async Task While_files_convert_the_modal_waits_for_the_queue()
    {
        var busy = true;
        var (gate, directory) = Make(latest: "26.12.1501", current: "26.12.0101", () => busy);
        try
        {
            await gate.CheckAsync(TestContext.Current.CancellationToken);
            Assert.True(gate.IsBlocked);
            Assert.Null(gate.Dialog);
            busy = false;
            gate.OnIdle();
            Assert.NotNull(gate.Dialog);
        }
        finally
        {
            gate.Dialog?.Close();
            System.IO.Directory.Delete(directory, true);
        }
    }
}
