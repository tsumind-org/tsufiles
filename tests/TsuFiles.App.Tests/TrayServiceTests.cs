// Tray visibility follows the macOS menu bar preference without changing other platforms.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Microsoft.Extensions.Logging.Abstractions;
using TsuFiles.App.Services;
using TsuFiles.Core.Localization;
using TsuFiles.Core.Settings;
using TsuFiles.Core.Updates;

namespace TsuFiles.App.Tests;

[Collection("MainWindow")]
public sealed class TrayServiceTests
{
    [AvaloniaFact]
    public void Mac_tray_visibility_follows_preference_and_non_mac_tray_stays_visible()
    {
        TestServices.EnsureInitialized("en");
        var app = Application.Current!;
        var directory = Directory.CreateTempSubdirectory("tsufiles-tray-").FullName;
        try
        {
            var store = new UserDataStore(directory);
            store.Load();
            store.Settings.ShowMenuBarIcon = false;
            store.SaveSettings();
            var platform = new IconPlatform { SupportsDockVisibility = true };
            var service = new TrayService(store, AppHost.Get<ILocalizer>(), platform, AppHost.Get<WindowService>(),
                AppHost.Get<UpdateService>(), Badge());
            try
            {
                service.Create(app);
                var icon = Assert.Single(TrayIcon.GetIcons(app)!);
                Assert.False(icon.IsVisible);

                store.Settings.ShowMenuBarIcon = true;
                store.SaveSettings();
                Assert.True(icon.IsVisible);
            }
            finally
            {
                service.Dispose();
            }

            var nonMacStore = new UserDataStore(Path.Combine(directory, "non-mac"));
            nonMacStore.Load();
            nonMacStore.Settings.ShowMenuBarIcon = false;
            nonMacStore.SaveSettings();
            var nonMacService = new TrayService(nonMacStore, AppHost.Get<ILocalizer>(), new IconPlatform(),
                AppHost.Get<WindowService>(), AppHost.Get<UpdateService>(), Badge());
            try
            {
                nonMacService.Create(app);
                Assert.True(Assert.Single(TrayIcon.GetIcons(app)!).IsVisible);
            }
            finally
            {
                nonMacService.Dispose();
            }
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    private static UpdateBadgeService Badge() => new(NullLogger<UpdateBadgeService>.Instance);

    // TsuFiles (APP_INTEGRITY 2.6): khay đổi sang biểu tượng đã ghép, tooltip = nhãn trợ năng nguyên văn; k = 0 ⇒ gỡ.
    [AvaloniaFact]
    public void The_tray_shows_the_update_badge_label_and_drops_it_when_up_to_date()
    {
        TestServices.EnsureInitialized("vi");
        var app = Application.Current!;
        var directory = Directory.CreateTempSubdirectory("tsufiles-tray-badge-").FullName;
        try
        {
            var store = new UserDataStore(directory);
            store.Load();
            var badge = Badge();
            var service = new TrayService(store, AppHost.Get<ILocalizer>(), new IconPlatform(), AppHost.Get<WindowService>(),
                AppHost.Get<UpdateService>(), badge);
            try
            {
                service.Create(app);
                var icon = Assert.Single(TrayIcon.GetIcons(app)!);
                var plainTip = icon.ToolTipText;
                var plainIcon = icon.Icon;
                Assert.DoesNotContain("cập nhật", plainTip ?? "", StringComparison.Ordinal);

                badge.Level = BadgeLevel.Warning;
                Assert.Equal("Có phiên bản mới - cần cập nhật", icon.ToolTipText);
                var warningIcon = icon.Icon;
                Assert.NotSame(plainIcon, warningIcon); // đúng tệp nào: UpdateBadgeServiceTests (headless không đọc lại được biểu tượng)

                badge.Level = BadgeLevel.Critical;
                Assert.Equal("Đã cũ nhiều phiên bản - cần cập nhật ngay", icon.ToolTipText);

                var criticalIcon = icon.Icon;
                Assert.NotSame(warningIcon, criticalIcon);

                badge.Level = BadgeLevel.None;
                Assert.NotSame(criticalIcon, icon.Icon);
                Assert.Equal(plainTip, icon.ToolTipText);
            }
            finally
            {
                service.Dispose();
            }
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }
}
