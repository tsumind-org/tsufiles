// Opens windows and dialogs: the main (settings) window, the preset popup, confirmations and toasts.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TsuFiles.App.ViewModels;
using TsuFiles.App.Views;
using TsuFiles.Core.Conversion;
using TsuFiles.Core.Formats;
using TsuFiles.Core.Localization;
using TsuFiles.Core.Presets;
using TsuFiles.Core.Settings;

namespace TsuFiles.App.Services;

public sealed class WindowService(ILocalizer loc, IServiceProvider services, MemoryTrimmer trimmer)
{
    private MainWindow? _main;
    private MainWindowPlacement? _mainPlacement;
    private ToastWindow? _toast;
    private EngineSetupWindow? _engineSetup;
    private UpdateNoticeWindow? _updateNotice;
    private UpdateProgressWindow? _updateProgress;
    internal UpdateProgressWindow? UpdateProgress => _updateProgress;
    internal UpdateNoticeWindow? UpdateNotice => _updateNotice;

    /// <summary>
    /// TsuFiles (APP_INTEGRITY 2.2): modal khoá đang hiện. Khi đó không mở thẻ báo, hộp tiến trình cập nhật nào khác ("Để sau" cạnh
    /// modal khoá - REL1 R4): modal tự có tiến trình, lỗi, Thử lại. Câu hỏi bắt buộc thì mở trên chính modal.
    /// </summary>
    private Window? LockDialog => services.GetService<ForcedUpdateService>()?.Dialog;

    /// <summary>TsuFiles: modal khoá đang hiện (vòng chọn không nhận thêm tệp ẩn sau nó).</summary>
    internal bool IsLocked => LockDialog is not null;

    /// <summary>
    /// TsuFiles (APP_INTEGRITY 2.2): đang khoá ⇒ đưa modal lên trước, true; lối mở cửa sổ khác (cửa sổ chính, vòng chọn) dừng
    /// ở đây. Khoá còn chờ hàng đợi (modal chưa hiện) ⇒ false, vẫn dùng được để xem tiến độ.
    /// </summary>
    public bool ActivateLockIfShown() => services.GetService<ForcedUpdateService>()?.ActivateIfBlocked() == true;
    private EngineUpdateNoticeWindow? _engineNotice;
    private FormatRequestNoticeWindow? _formatRequestNotice;
    private WhatsNewWindow? _whatsNew;

    internal FormatRequestNoticeWindow? FormatRequestNotice => _formatRequestNotice;

    private MergeOrderWindow? _mergeOrder;

    internal MergeOrderWindow? MergeOrder => _mergeOrder;

    private void PrepareWindow(Window window) => services.GetService<ThemeService>()?.ApplyWindowClass(window);

    /// <summary>
    /// Reviews the order of a merge (<paramref name="preset"/>, when given, names the button). For "Merge images" the
    /// layout is chosen too and written into <paramref name="preset"/>. Closing or cancelling starts no conversion.
    /// <paramref name="keepOrder"/>: the files start in the order given (see <see cref="MergeOrderViewModel"/>).
    /// </summary>
    public async Task<IReadOnlyList<string>?> ChooseMergeOrderAsync(IReadOnlyList<string> files, Preset? preset = null, bool keepOrder = false)
    {
        _mergeOrder?.Close();
        var images = preset is { JoinsImages: true };
        var vm = new MergeOrderViewModel(files, images ? preset!.Image : null, keepOrder, loc);
        var dialog = new MergeOrderWindow { DataContext = vm };
        if (preset is not null)
            dialog.StartMerge.Content = loc.DisplayName(preset);
        if (images)
        {
            // Room for the layout below the list.
            dialog.Height = 690;
            dialog.MinHeight = 590;
        }
        PrepareWindow(dialog);
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        dialog.Closed += (_, _) =>
        {
            if (_mergeOrder == dialog) _mergeOrder = null;
            closed.TrySetResult();
        };
        _mergeOrder = dialog;
        dialog.Show();
        dialog.Activate();
        await closed.Task;
        if (dialog.Result is not null && images)
            vm.ApplyTo(preset!.Image);
        vm.Dispose();
        return dialog.Result;
    }

    /// <summary>
    /// "Ask every time" (#521): one save dialog for the batch, starting in the first source's folder. One result is
    /// saved under a name (<see cref="AskedLocation.ForFile"/>), several go into a folder. Null when cancelled.
    /// </summary>
    /// <param name="oneResult">The batch makes one file (a single source, or a merge of several).</param>
    public async Task<Preset?> AskSaveLocationAsync(IReadOnlyList<string> sources, Preset preset, bool oneResult)
    {
        if (sources.Count == 0)
            return null;

        // The donut has closed and the main window may be in the tray: a small window of its own owns the dialog.
        var host = new Window
        {
            Width = 1,
            Height = 1,
            Opacity = 0,
            ShowInTaskbar = false,
            // Keep activated on Windows so SetForegroundWindow brings the dialog above Explorer; macOS suppresses it to stay on the active Space.
            ShowActivated = !OperatingSystem.IsMacOS(),
            WindowDecorations = WindowDecorations.None,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            Title = "TsuFiles",
        };
        var platform = services.GetRequiredService<TsuFiles.Core.Platform.IPlatformServices>();
        // Move to active Space before Show() so collection behavior is set before Avalonia maps the NSWindow onto WindowServer (#596).
        if (host.TryGetPlatformHandle()?.Handle is { } handle)
            platform.MoveToActiveSpace(handle);
        host.Show();
        try
        {
            var storage = host.StorageProvider;
            var startFolder = Path.GetDirectoryName(Path.GetFullPath(sources[0]));
            if (string.IsNullOrEmpty(startFolder) || (preset.IsCopyToFolder && !Directory.Exists(startFolder)))
                startFolder = platform.DownloadsFolder;
            var start = await storage.TryGetFolderFromPathAsync(startFolder);
            if (oneResult)
            {
                var extension = AskedLocation.Extension(preset, sources[0]);
                var file = await storage.SaveFilePickerAsync(new Avalonia.Platform.Storage.FilePickerSaveOptions
                {
                    Title = loc["ask.save_title"],
                    SuggestedStartLocation = start,
                    SuggestedFileName = AskedLocation.SuggestedName(preset, loc.DisplayName(preset), sources[0], Directory.Exists(sources[0])),
                    DefaultExtension = extension.Length == 0 ? null : extension,
                    ShowOverwritePrompt = !preset.IsCopyToFolder,
                });
                return file?.TryGetLocalPath() is { } path ? AskedLocation.ForFile(preset, path) : null;
            }
            var folders = await storage.OpenFolderPickerAsync(new Avalonia.Platform.Storage.FolderPickerOpenOptions
            {
                Title = loc["ask.folder_title"],
                SuggestedStartLocation = start,
                AllowMultiple = false,
            });
            return folders.FirstOrDefault()?.TryGetLocalPath() is { } folder ? AskedLocation.ForFolder(preset, folder) : null;
        }
        finally
        {
            host.Close();
        }
    }

    public MainWindow? Main => _main;

    /// <summary>
    /// Shows (or brings to front) the main window, optionally on a page. Going to the tray closes it
    /// (<see cref="MainWindow.HideToTray"/>): a new one opens where and on the page the last one was. There is never
    /// more than one: a call made while one is being built (a tray click handled meanwhile) goes to that one, and one
    /// that is being released is left to close while a new one opens.
    /// </summary>
    public void ShowMain(string? page = null)
    {
        // TsuFiles: đang bị cổng phiên bản khoá ⇒ chỉ đưa modal lên (APP_INTEGRITY 2.2: không còn gì khác để bấm).
        if (ActivateLockIfShown())
            return;
        if (_openingMain)
        {
            _openingMainPage = page ?? _openingMainPage;
            return;
        }
        Motion.Refresh();
        if (_main is { IsReleased: true })
            _main = null; // closing for real (or closed): it can't be shown again
        if (_main is null)
        {
            _openingMain = true;
            _openingMainPage = null;
            try
            {
                _main = CreateMain(page);
            }
            finally
            {
                _openingMain = false;
            }
            page = _openingMainPage ?? page;
        }
        var main = _main;
        // Any other main window still alive goes to the tray (and is released) instead of staying next to this one.
        foreach (var other in _mains.ToArray())
            if (other != main && !other.IsReleased)
                other.HideToTray();
        if (page is not null && main.DataContext is MainWindowViewModel vm)
            vm.Navigate(page);

        if (!main.IsVisible)
            main.Show();
        if (main.WindowState == WindowState.Minimized)
            main.WindowState = WindowState.Normal;
        main.Activate();
    }

    private MainWindow CreateMain(string? page)
    {
        var model = ActivatorUtilities.CreateInstance<MainWindowViewModel>(services);
        var main = new MainWindow { DataContext = model };
        PrepareWindow(main);
        var store = services.GetService<UserDataStore>();
        // Where it was last time: this run's, else the one settings.json kept from the last run (#586).
        var placement = _mainPlacement ?? MainWindowPlacement.From(store?.Settings.MainWindow);
        placement.ApplyTo(main);
        if (page is null && placement.Page.Length > 0)
            model.Navigate(placement.Page);
        // TsuFiles: quay lại sau ≥ 30 phút ở nền ⇒ kiểm lại bản kê phiên bản (APP_INTEGRITY 2.2).
        if (services.GetService<ForcedUpdateService>() is { } gate)
        {
            main.Deactivated += (_, _) => gate.OnDeactivated();
            main.Activated += (_, _) => gate.OnActivated();
        }
        main.Closing += (_, _) =>
        {
            // While it is still on screen: the release closes it hidden, when its position may no longer be known.
            if (!main.IsVisible)
                return;
            // Maximized or minimized it keeps the size it had before: on the first close of a run, the one it opened with.
            _mainPlacement = MainWindowPlacement.Of(main, model, _mainPlacement ?? placement);
            store?.SaveMainWindow(_mainPlacement.ToBounds());
        };
        main.Closed += (_, _) =>
        {
            _mains.Remove(main);
            if (_main == main)
                _main = null;
            model.Dispose();
            trimmer.Request();
        };
        _mains.Add(main);
        return main;
    }

    // Every main window that isn't closed yet: normally just _main, plus one that is being released.
    private readonly List<MainWindow> _mains = [];
    private bool _openingMain;
    private string? _openingMainPage;

    /// <summary>
    /// Shows a version's "What's new" slides, centred on the main window when it is open; a second call replaces the
    /// open window's slides.
    /// </summary>
    public void ShowWhatsNew(Controls.SlideDeck deck)
    {
        _whatsNew?.Close();
        Motion.Refresh();
        var window = new WhatsNewWindow(deck, loc);
        PrepareWindow(window);
        window.Closed += (_, _) =>
        {
            if (_whatsNew == window)
                _whatsNew = null;
            trimmer.Request();
        };
        _whatsNew = window;
        if (_main is { IsVisible: true } main && main.WindowState != WindowState.Minimized)
        {
            window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            window.Show(main);
        }
        else
            window.Show();
        window.Activate();
    }

    internal WhatsNewWindow? WhatsNew => _whatsNew;

    /// <summary>Opens the optional-engine choice (first run); a second call brings the open window to front.</summary>
    /// <summary>
    /// Shows the engine choice. With <paramref name="install"/> (packages picked in the installer) the downloads start
    /// right away, and nothing opens when all of them are installed already.
    /// </summary>
    public void ShowEngineSetup(IReadOnlyCollection<string>? install = null)
    {
        if (_engineSetup is not null)
        {
            if (install is not null && _engineSetup.DataContext is EngineSetupViewModel open)
                open.InstallNow(install);
            _engineSetup.Activate();
            return;
        }
        var vm = ActivatorUtilities.CreateInstance<EngineSetupViewModel>(services);
        if (install is not null && !vm.InstallNow(install))
            return;
        _engineSetup = new EngineSetupWindow { DataContext = vm };
        PrepareWindow(_engineSetup);
        _engineSetup.Closed += (_, _) => _engineSetup = null;
        _engineSetup.Show();
    }

    /// <summary>Creates the toast window once; it shows and hides itself with the job list.</summary>
    public void EnsureToast()
    {
        if (_toast is null)
        {
            _toast = new ToastWindow { DataContext = services.GetRequiredService<ConversionService>() };
            PrepareWindow(_toast);
        }
    }

    /// <summary>Shows the "new version available" card in the bottom-right corner (above a visible toast).</summary>
    public void ShowUpdateNotice(string version)
    {
        if (LockDialog is not null)
            return;
        _updateNotice?.Close();
        var notice = new UpdateNoticeWindow(services.GetRequiredService<UpdateService>(), loc, loc.Format("update.notice_title", version))
        {
            BottomOffset = _toast is { IsVisible: true } toast
                ? (int)Math.Ceiling(toast.Bounds.Height * (toast.Screens.Primary?.Scaling ?? 1))
                : 0,
        };
        PrepareWindow(notice);
        notice.Closed += (_, _) =>
        {
            if (_updateNotice == notice)
                _updateNotice = null;
        };
        _updateNotice = notice;
        notice.Show();
    }

    /// <summary>
    /// Starts downloading and installing an update, and opens the progress dialog.
    /// Used by the sidebar, About page, and tray menu (the update notice has its own progress bar).
    /// </summary>
    public async Task StartUpdateAsync(UpdateService updates)
    {
        if (updates.IsBusy)
        {
            ShowUpdateProgress(updates);
            return;
        }

        var update = updates.UpdateAsync();
        ShowUpdateProgress(updates);
        await update;
    }

    /// <summary>Shows the update download progress dialog with a progress bar.</summary>
    public void ShowUpdateProgress(UpdateService updates)
    {
        if (LockDialog is not null || (!updates.IsBusy && updates.Step == UpdateStep.Idle))
            return;

        if (_updateProgress is not null)
        {
            _updateProgress.Activate();
            return;
        }

        _updateNotice?.Close();
        var dialog = new UpdateProgressWindow(updates, loc);
        if (_main is { IsVisible: true } main && main.WindowState != WindowState.Minimized)
        {
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            dialog.Show(main);
        }
        else
        {
            dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            dialog.ShowInTaskbar = true;
            dialog.Show();
        }

        dialog.Closed += (_, _) =>
        {
            if (_updateProgress == dialog)
                _updateProgress = null;
        };
        _updateProgress = dialog;
        dialog.Activate();
    }

    /// <summary>
    /// Says that engines the user downloaded have a newer version. "Update" queues them (one after another) and opens
    /// Settings → Engines to show the progress.
    /// </summary>
    public void ShowEngineUpdateNotice(IReadOnlyList<EnginePackageState> outdated)
    {
        if (LockDialog is not null)
            return;
        _engineNotice?.Close();
        var downloads = services.GetRequiredService<EngineDownloadService>();
        var caption = string.Join(" · ", outdated.Select(p => $"{p.Name.Split(" (")[0]} {p.Version}"));
        var notice = new EngineUpdateNoticeWindow(caption, () =>
        {
            foreach (var package in outdated)
                _ = downloads.InstallAsync(package);
            ShowMain("engines");
        })
        {
            BottomOffset = _updateNotice is { IsVisible: true } update
                ? (int)Math.Ceiling(update.Bounds.Height * (update.Screens.Primary?.Scaling ?? 1))
                : 0,
        };
        PrepareWindow(notice);
        notice.Closed += (_, _) =>
        {
            if (_engineNotice == notice)
                _engineNotice = null;
        };
        _engineNotice = notice;
        notice.Show();
    }

    /// <summary>Shows the "TsuFiles is running as administrator" card in the bottom-right corner (once per run).</summary>
    public void ShowElevationNotice()
    {
        if (_elevationNoticeShown)
            return;
        _elevationNoticeShown = true;
        var elevation = new ElevationNoticeWindow(services.GetRequiredService<ElevationService>());
        PrepareWindow(elevation);
        elevation.Show();
    }

    private bool _elevationNoticeShown;

    /// <summary>
    /// Shows the "TsuFiles can't convert .ncm files yet" card with "Request this format", replacing an earlier one.
    /// </summary>
    public void ShowFormatRequestNotice(IReadOnlyList<string> extensions)
    {
        _formatRequestNotice?.Close();
        var notice = new FormatRequestNoticeWindow(extensions, loc.Format("format_request.notice_title", FormatRequest.Label(extensions)));
        PrepareWindow(notice);
        notice.Closed += (_, _) =>
        {
            if (_formatRequestNotice == notice)
                _formatRequestNotice = null;
        };
        _formatRequestNotice = notice;
        notice.Show();
    }

    /// <summary>Simple yes/no confirmation.</summary>
    public Task<bool> ConfirmAsync(Window owner, string message, bool destructive = false) =>
        ShowMessageAsync(owner, message, destructive, withCancel: true);

    /// <summary>A message with only an OK button. Without a visible owner it shows on its own, centred on the screen.</summary>
    public Task MessageAsync(Window? owner, string message) => ShowMessageAsync(owner, message, destructive: false, withCancel: false);

    /// <summary>
    /// The in-app update failed. The notice card, when it is open, shows the sentence with Retry and the manual link
    /// itself; otherwise the progress dialog stays open with them. No browser opens unless the user clicks the link
    /// (APP_INTEGRITY.md 2.7 bước 5).
    /// </summary>
    public Task ShowUpdateFailedAsync()
    {
        if (_updateNotice is { IsVisible: true })
            return Task.CompletedTask;
        // Modal khoá đã ẩn vào khay (nút X) hoặc thu nhỏ trong lúc tải: đưa lên lại, lỗi và Thử lại nằm trên chính nó.
        if (services.GetService<ForcedUpdateService>()?.ActivateIfBlocked() == true)
            return Task.CompletedTask;
        ShowUpdateProgress(services.GetRequiredService<UpdateService>());
        return Task.CompletedTask;
    }

    /// <summary>
    /// Right before the installer closes TsuFiles (<see cref="UpdateService.BeforeInstall"/>): running
    /// conversions are the user's to give up, so ask; then save what is on screen for the new version
    /// (<see cref="UpdateResume"/>). False: the user keeps working, the update stops.
    /// </summary>
    public async Task<bool> PrepareForUpdateAsync()
    {
        Window? owner = LockDialog is { } locked ? locked // câu hỏi đi kèm modal khoá, không mở cạnh nó
            : _updateProgress is { IsVisible: true } progress ? progress
            : _main is { IsVisible: true } main ? main
            : _updateNotice;
        var conversions = services.GetRequiredService<ConversionService>();
        if (conversions.Jobs.Any(j => j.Job.State is JobState.Queued or JobState.Running)
            && !await ShowMessageAsync(owner, loc["update.confirm_busy"], destructive: false, withCancel: true))
            return false;
        try
        {
            UpdateResume.Save(services.GetRequiredService<UserDataStore>().Directory, CurrentView(), DateTimeOffset.UtcNow);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Only the page to reopen is lost: the update goes on.
            services.GetService<ILogger<WindowService>>()?.LogWarning(ex, "Could not save the screen to reopen after the update");
        }
        return true;
    }

    /// <summary>What is on screen now: the main window's page, and whether it is open (not in the tray).</summary>
    internal UpdateResume CurrentView()
    {
        var main = _main is { IsReleased: false } m ? m : null;
        var page = (main?.DataContext as MainWindowViewModel)?.SelectedItem?.Key;
        return new UpdateResume(page, main is { IsVisible: true });
    }

    /// <summary>
    /// First start after an in-app update (--whats-new): opens the main window on the page it had, when it was open
    /// (APP_INTEGRITY.md 2.7 bước 4). True when it did; the saved state is used once.
    /// </summary>
    public bool ResumeAfterUpdate(string dataDirectory)
    {
        if (UpdateResume.Take(dataDirectory, DateTimeOffset.UtcNow) is not { WindowShown: true } resume)
            return false;
        ShowMain(resume.Page);
        return true;
    }

    private async Task<bool> ShowMessageAsync(Window? owner, string message, bool destructive, bool withCancel)
    {
        var dialog = new Window
        {
            Title = loc["app.name"],
            Width = 400,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ShowInTaskbar = false,
        };
        PrepareWindow(dialog);
        Motion.Track(dialog);
        // Hộp chỉ báo tin (một nút) không có gì để xác nhận: nút là "Đóng".
        var yes = new Button { Content = loc[destructive ? "common.delete" : withCancel ? "common.ok" : "common.close"], IsDefault = true };
        yes.Classes.Add("accent");
        var no = new Button { Content = loc["common.cancel"], IsCancel = true };
        var answer = false;
        yes.Click += (_, _) => { answer = true; dialog.Close(true); };
        no.Click += (_, _) => dialog.Close(false);
        no.IsVisible = withCancel;
        dialog.Content = new StackPanel
        {
            Margin = new Thickness(22),
            Spacing = 18,
            Children =
            {
                new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Spacing = 8,
                    Children = { no, yes },
                },
            },
        };
        UiZoom.Track(dialog);
        // Cửa sổ chủ đang thu nhỏ thì câu hỏi cũng không thấy được và việc đang chờ trả lời đứng lại.
        if (owner is { IsVisible: true, WindowState: WindowState.Minimized })
            owner.WindowState = WindowState.Normal;
        if (owner is { IsVisible: true })
            return await dialog.ShowDialog<bool>(owner);

        // From the tray or the bottom-right notice there is no window to sit on: a normal window on top instead.
        var closed = new TaskCompletionSource();
        dialog.Closed += (_, _) => closed.TrySetResult();
        dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        dialog.ShowInTaskbar = true;
        dialog.Topmost = true;
        dialog.Show();
        dialog.Activate();
        await closed.Task;
        return answer;
    }

    private static Window? MainWindowOrNull() =>
        (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;

    /// <summary>
    /// Where the main window was and which page it showed, for the next one. The page stays within this run; the rest is
    /// also kept in settings.json for the next start (<see cref="AppSettings.MainWindow"/>).
    /// </summary>
    internal sealed record MainWindowPlacement(PixelPoint? Position, Size? Size, bool Maximized, string Page)
    {
        /// <summary>Room left between the window and the edges of its screen's working area.</summary>
        internal const double Margin = 8;

        /// <summary>The title bar and borders around the content, which the size (the content's) doesn't count.</summary>
        internal const double Frame = 40;

        /// <summary>The window's placement. Maximized or minimized, it keeps the position and size it had before.</summary>
        public static MainWindowPlacement Of(MainWindow window, MainWindowViewModel vm, MainWindowPlacement? last) =>
            window.WindowState switch
            {
                WindowState.Normal => new(window.Position, window.ClientSize, false, vm.SelectedItem.Key),
                WindowState.Maximized => (last ?? new(null, null, false, "")) with { Maximized = true, Page = vm.SelectedItem.Key },
                _ => (last ?? new(null, null, false, "")) with { Page = vm.SelectedItem.Key },
            };

        /// <summary>The placement settings.json kept, without a page; nothing (the designed size) when it kept none.</summary>
        public static MainWindowPlacement From(WindowBounds? bounds)
        {
            if (bounds is null)
                return new(null, null, false, "");
            PixelPoint? position = bounds is { X: { } x, Y: { } y } ? new PixelPoint(x, y) : null;
            // A size settings.json can't have come from (hand-edited, damaged) is left out.
            Size? size = bounds is { Width: { } w, Height: { } h } && double.IsFinite(w) && double.IsFinite(h) && w >= 100 && h >= 100
                ? new Size(w, h)
                : null;
            return new(position, size, bounds.Maximized, "");
        }

        public WindowBounds ToBounds() => new()
        {
            X = Position?.X,
            Y = Position?.Y,
            Width = Size?.Width,
            Height = Size?.Height,
            Maximized = Maximized,
        };

        public void ApplyTo(MainWindow window)
        {
            // On a screen that is still there (a monitor may have been unplugged since), else the primary one, where the
            // window then opens centred.
            var screen = Position is { } at ? window.Screens.ScreenFromPoint(at) : null;
            var place = screen is null ? null : Position;
            screen ??= window.Screens.Primary;
            var size = Size ?? new Size(window.Width, window.Height);
            if (screen is { Scaling: > 0 })
            {
                var fitted = Fit(screen.WorkingArea, screen.Scaling, place, size, new Size(window.MinWidth, window.MinHeight));
                window.MinWidth = fitted.Min.Width;
                window.MinHeight = fitted.Min.Height;
                size = fitted.Size;
                place = fitted.Position;
            }
            if (place is { } position)
            {
                window.WindowStartupLocation = WindowStartupLocation.Manual;
                window.Position = position;
            }
            window.Width = size.Width;
            window.Height = size.Height;
            if (Maximized)
                window.WindowState = WindowState.Maximized;
        }

        /// <summary>
        /// The main window on a screen whose working area is <paramref name="area"/> (pixels, at <paramref name="scaling"/>):
        /// <paramref name="size"/> made to fit the area less <see cref="Margin"/> and <see cref="Frame"/>, the
        /// <paramref name="min"/>imum lowered where the area is smaller than it, and <paramref name="position"/> moved
        /// back inside the area where the window would stick out (null stays null: the window opens centred).
        /// </summary>
        internal static (Size Size, Size Min, PixelPoint? Position) Fit(PixelRect area, double scaling, PixelPoint? position, Size size, Size min)
        {
            var room = new Size(Math.Max(1, area.Width / scaling - 2 * Margin), Math.Max(1, area.Height / scaling - 2 * Margin - Frame));
            var fitted = new Size(Math.Min(size.Width, room.Width), Math.Min(size.Height, room.Height));
            var fittedMin = new Size(Math.Min(min.Width, fitted.Width), Math.Min(min.Height, fitted.Height));
            if (position is not { } at)
                return (fitted, fittedMin, null);
            // The whole window in pixels, frame included, and the corner that keeps it inside the area.
            var width = (int)Math.Ceiling(fitted.Width * scaling);
            var height = (int)Math.Ceiling((fitted.Height + Frame) * scaling);
            var x = Math.Clamp(at.X, area.X, Math.Max(area.X, area.Right - width));
            var y = Math.Clamp(at.Y, area.Y, Math.Max(area.Y, area.Bottom - height));
            return (fitted, fittedMin, new PixelPoint(x, y));
        }
    }
}
