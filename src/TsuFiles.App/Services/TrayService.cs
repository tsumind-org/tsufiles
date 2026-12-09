// System tray icon: open settings, pause gestures, install a new version, quit.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform;
using TsuFiles.Core.Localization;
using TsuFiles.Core.Platform;
using TsuFiles.Core.Settings;

namespace TsuFiles.App.Services;

public sealed class TrayService(UserDataStore store, ILocalizer loc, IPlatformServices platform, WindowService windows,
    UpdateService updates, UpdateBadgeService badge)
{
    private TrayIcon? _tray;
    private NativeMenuItem? _open, _pause, _quit, _update;

    public void Create(Application app)
    {
        // TsuFiles (APP_INTEGRITY 2.6): biểu tượng đã ghép huy hiệu "bản cũ" khi chậm bản (UpdateBadgeService).
        using var iconStream = badge.OpenTrayIcon();
        _open = new NativeMenuItem();
        _open.Click += (_, _) => windows.ShowMain();
        _pause = new NativeMenuItem();
        _pause.Click += (_, _) =>
        {
            store.Settings.Paused = !store.Settings.Paused;
            store.SaveSettings();
        };
        _quit = new NativeMenuItem();
        _quit.Click += (_, _) => (app.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown();
        _update = new NativeMenuItem();
        _update.Click += async (_, _) => await windows.StartUpdateAsync(updates);

        _tray = new TrayIcon
        {
            Icon = new WindowIcon(iconStream),
            // Set before the icon is attached: on macOS Avalonia passes the tooltip to native code, which can't take null.
            ToolTipText = TsuFiles.Core.ForkDefaults.DisplayName, // TsuFiles: tên hiển thị
            Menu = new NativeMenu { Items = { _open, _pause, new NativeMenuItemSeparator(), _quit } },
            IsVisible = platform.SupportsDockVisibility ? store.Settings.ShowMenuBarIcon : true,
        };
        _tray.Clicked += (_, _) => windows.ShowMain();
        TrayIcon.SetIcons(app, [_tray]);

        Refresh();
        loc.LanguageChanged += (_, _) => Refresh();
        store.SettingsChanged += (_, _) => Refresh();
        badge.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(UpdateBadgeService.Level) or nameof(UpdateBadgeService.HighContrast))
                RefreshIcon();
        };
        updates.PropertyChanged += (_, e) =>
        {
            if (UpdateTexts.Affects(e.PropertyName))
                Refresh();
        };
    }

    private void Refresh()
    {
        if (_tray?.Menu is not { } menu)
            return;
        _tray.IsVisible = platform.SupportsDockVisibility ? store.Settings.ShowMenuBarIcon : true;
        // "Update to x.y.z" sits at the top of the menu while a newer release is out ("Downloading… 42%" meanwhile).
        if (updates.LatestVersion is { } latest)
        {
            _update!.Header = updates.Step is UpdateStep.Downloading or UpdateStep.Installing
                ? UpdateTexts.Short(updates, loc)
                : loc.Format("tray.update", latest);
            if (!menu.Items.Contains(_update))
                menu.Items.Insert(0, _update);
        }
        else
        {
            menu.Items.Remove(_update!);
        }
        _open!.Header = loc["tray.open"];
        _pause!.Header = store.Settings.Paused ? loc["tray.resume"] : loc["tray.pause"];
        _quit!.Header = loc["tray.quit"];
        var drag = store.Settings.Triggers.FirstOrDefault(t => t.Enabled && t.Kind == TriggerKind.Drag);
        // TsuFiles (APP_INTEGRITY 2.6): đang có huy hiệu ⇒ tooltip là nhãn trợ năng nguyên văn.
        _tray.ToolTipText = badge.Label ?? (store.Settings.Paused
            ? loc["triggers.paused"]
            : loc.Format("tray.tooltip", drag is null ? "—" : GestureText.Modifiers(drag.Modifiers)));
    }

    private void RefreshIcon()
    {
        if (_tray is null)
            return;
        using var iconStream = badge.OpenTrayIcon();
        _tray.Icon = new WindowIcon(iconStream);
        Refresh();
    }

    public void Dispose() => _tray?.Dispose();
}
