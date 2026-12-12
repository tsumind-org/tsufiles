// TsuFiles (Phase REL1 R2, APP_INTEGRITY.md 2.2, 2.7, I6): cổng phiên bản theo bản kê chung có chữ ký (lõi ở
// Core/Updates/ManifestGate.cs). Có bản mới trên kênh + nền tảng của bản này ⇒ dừng dịch vụ nền và hiện modal khoá giao
// diện TsuFiles (nút X chỉ ẩn vào khay), đúng hai nút "Cập nhật ngay" (cập nhật một chạm ngay trong modal: tiến trình, Huỷ, Thử lại, Tải
// thủ công) và "Xuất dữ liệu". Bản kê cũ files.tsumind.com/phien-ban.json chỉ còn cho bản 2.4.x đã cài (mục 2.5).

using System.ComponentModel;
using System.Net;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Microsoft.Extensions.Logging;
using TsuFiles.Core.Localization;
using TsuFiles.Core.Settings;
using TsuFiles.Core.Updates;

namespace TsuFiles.App.Services;

public sealed class ForcedUpdateService
{
    private readonly UserDataStore _store;
    private readonly UpdateService _updates;
    private readonly ILocalizer _loc;
    private readonly ILogger<ForcedUpdateService> _log;
    private readonly ManifestGate _gate;
    private readonly GateSchedule _schedule;
    private readonly string _currentVersion;
    private DispatcherTimer? _timer;
    private DispatcherTimer? _pending;
    private Window? _dialog;

    public ForcedUpdateService(UserDataStore store, UpdateService updates, ILocalizer loc, ILogger<ForcedUpdateService> log)
        : this(store, updates, loc, log, DefaultSource(), null, UpdateService.CurrentVersion, () => DateTimeOffset.UtcNow)
    {
    }

    /// <summary>Test: nguồn bản kê, khoá thử và phiên bản giả lập (APP_INTEGRITY 6 "bản cũ thấy yêu cầu cập nhật").</summary>
    internal ForcedUpdateService(UserDataStore store, UpdateService updates, ILocalizer loc, ILogger<ForcedUpdateService> log,
        IVersionSource source, IReadOnlyDictionary<string, ReadOnlyMemory<byte>>? keys, string currentVersion, Func<DateTimeOffset> clock)
    {
        _store = store;
        _updates = updates;
        _loc = loc;
        _log = log;
        _currentVersion = currentVersion;
        _gate = new ManifestGate(source, new VersionManifestCache(Path.Combine(store.Directory, "ban-ke")), clock, keys);
        _schedule = new GateSchedule(clock);
        // APP_INTEGRITY 2.7 (f): bản kê có chữ ký đòi bản nào thì chỉ cài đúng bản đó (Latest chỉ có khi bản kê đã kiểm chữ ký khoá).
        // Đọc lại ngay trước khi cập nhật (RefreshSignedLatestAsync): khoá rồi thì lịch thôi kiểm, Last có thể cũ hơn Release mới.
        updates.SignedLatest = () => _signedLatest;
    }

    /// <summary>Kênh của bản này trong bản kê: trình quản lý gói đã cài nó, còn lại là GitHub Release (Setup, bản di động).</summary>
    public static string Channel => UpdateService.PackageInstall?.Manager switch
    {
        PackageManager.Scoop => "scoop",
        PackageManager.Winget => "winget",
        _ => "github",
    };

    public static string Platform => OperatingSystem.IsWindows() ? "windows" : OperatingSystem.IsMacOS() ? "macos" : "linux";

    private static HttpVersionSource DefaultSource()
    {
        // Không theo chuyển hướng (địa chỉ cố định, 3xx ⇒ lỗi), không cookie; thời hạn 5 giây do ManifestGate đặt.
        var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
        http.DefaultRequestHeaders.UserAgent.ParseAdd("TsuFiles");
        return new HttpVersionSource(http, HttpVersionSource.HeaderValue(UpdateService.CurrentVersion, Channel, Platform));
    }

    /// <summary>Đang bị khoá (đã nhận quyết định khoá).</summary>
    public bool IsBlocked => _schedule.IsLocked;

    /// <summary>Quyết định của lượt kiểm gần nhất (null trước lượt đầu) - huy hiệu "bản cũ" đọc mức từ đây.</summary>
    public GateDecision? Last { get; private set; }

    private volatile string? _signedLatest;

    /// <summary>Mỗi lượt kiểm xong (trên luồng giao diện).</summary>
    public event EventHandler<GateDecision>? Checked;

    /// <summary>Gọi khi khoá để dừng mọi dịch vụ nền (App gắn TriggerService, WatchFolderService, PhoneShareService).</summary>
    public Action? StopBackgroundServices { get; set; }

    /// <summary>Đang chuyển đổi tệp: modal chờ hàng đợi xong rồi mới hiện (App gắn JobQueue.IsBusy).</summary>
    public Func<bool> IsBusy { get; set; } = () => false;

    /// <summary>Kiểm khi mở rồi mỗi 6 giờ (APP_INTEGRITY 2.2).</summary>
    public void Start()
    {
        Dispatcher.UIThread.Post(async () => await CheckAsync());
        if (_timer is not null)
            return;
        _timer = new DispatcherTimer { Interval = GateSchedule.Period };
        _timer.Tick += async (_, _) =>
        {
            ShowPendingWhenIdle();
            await CheckAsync();
        };
        _timer.Start();
    }

    /// <summary>Cửa sổ chính mất focus / ẩn xuống khay.</summary>
    public void OnDeactivated() => _schedule.Deactivated();

    /// <summary>Cửa sổ chính được kích hoạt: ở nền ≥ 30 phút ⇒ kiểm lại.</summary>
    public void OnActivated()
    {
        ShowPendingWhenIdle();
        if (_schedule.Activated())
            Dispatcher.UIThread.Post(async () => await CheckAsync());
    }

    /// <summary>Hàng đợi chuyển đổi vừa xong: hiện modal đang chờ (nếu có).</summary>
    public void OnIdle()
    {
        if (_schedule.Idle() is { } pending)
        {
            _pending?.Stop();
            Block(pending);
        }
    }

    /// <summary>
    /// Khoá đang chờ hàng đợi: không dựa riêng vào sự kiện JobFinished (nó phát TRƯỚC khi hàng đợi giảm bộ đếm bận, nên lần
    /// cuối có thể vẫn thấy "bận") - mỗi 2 giây xem lại, hàng đợi rảnh thì hiện modal.
    /// </summary>
    private void ShowPendingWhenIdle()
    {
        if (_schedule.IsLocked && !_schedule.Shown && !IsBusy())
            OnIdle();
    }

    private void WatchPending()
    {
        if (_pending is not null || Application.Current is null)
            return;
        _pending = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _pending.Tick += (_, _) =>
        {
            if (_schedule.Shown)
                _pending.Stop();
            else
                ShowPendingWhenIdle();
        };
        _pending.Start();
    }

    /// <summary>
    /// Đã khoá: đưa modal lên trước thay vì mở cửa sổ khác (khay "Mở", lệnh từ lần chạy thứ hai). True khi đã chặn.
    /// </summary>
    public bool ActivateIfBlocked()
    {
        // Khoá còn chờ hàng đợi (modal chưa hiện): vẫn cho mở cửa sổ chính để xem tiến độ chuyển đổi.
        if (!_schedule.IsLocked || _dialog is not { } dialog)
            return false;
        dialog.Show();
        if (dialog.WindowState == WindowState.Minimized)
            dialog.WindowState = WindowState.Normal; // Activate không bung cửa sổ đang thu nhỏ
        dialog.Activate();
        return true;
    }

    /// <summary>Một lượt kiểm. Lỗi mạng hay bản kê hỏng không bao giờ khoá.</summary>
    public async Task<GateDecision?> CheckAsync(CancellationToken cancellationToken = default)
    {
        if (!_schedule.TryBeginCheck())
            return null;
        GateDecision? decision = null;
        try
        {
            decision = await _gate.CheckAsync(Channel, Platform, _currentVersion, cancellationToken);
            _log.LogInformation("Version gate: {Version} on {Channel}/{Platform}: {Status}, latest {Latest}, behind {Behind}, problem {Problem}, cache {Cache}",
                _currentVersion, Channel, Platform, decision.Status, decision.Latest, decision.Behind, decision.Problem, decision.FromCache);
        }
        finally
        {
            var show = _schedule.EndCheck(decision, IsBusy());
            if (decision is not null)
            {
                Last = decision;
                _signedLatest = decision.Latest?.Text;
                NotifyChecked(decision);
            }
            if (show is not null)
                Block(show);
            else if (_schedule.IsLocked && !_schedule.Shown)
                WatchPending();
        }
        return decision;
    }

    /// <summary>Người nghe (huy hiệu) chỉ là chỉ báo: lỗi của họ không được ngăn modal khoá hiện ra.</summary>
    private void NotifyChecked(GateDecision decision)
    {
        try
        {
            Checked?.Invoke(this, decision);
        }
        catch (Exception e)
        {
            _log.LogWarning(e, "A version gate listener failed");
        }
    }

    private void Block(GateDecision decision)
    {
        _log.LogWarning("{Version} is older than {Latest} on {Channel}: locking until updated", _currentVersion, decision.Latest, Channel);
        try
        {
            StopBackgroundServices?.Invoke();
        }
        catch (Exception e)
        {
            _log.LogWarning(e, "Could not stop background services before locking");
        }
        if (Application.Current is not null)
            ShowDialog(decision);
    }

    /// <summary>
    /// Modal khoá (APP_INTEGRITY 2.2): cửa sổ thường cỡ vừa giữa màn hình, KHÔNG che màn hình và KHÔNG luôn-trên-cùng, nên
    /// không cản người dùng làm việc với phần mềm khác; chỉ khoá vùng giao diện của TsuFiles (mọi cửa sổ khác của TsuFiles ẩn
    /// đi, bẫy focus). Người dùng vẫn thu nhỏ được; nút X / Alt+F4 chỉ ẨN modal vào khay (mở lại từ khay "Mở" hoặc lần chạy
    /// thứ hai), "Thoát" ở khay đóng hẳn. Đọc được bằng trình đọc màn hình.
    /// </summary>
    internal Window ShowDialog(GateDecision decision)
    {
        var current = ReleaseVersion.TryParse(_currentVersion);
        var title = new TextBlock
        {
            Text = UpdateRequiredText.Title,
            FontSize = 22,
            FontWeight = FontWeight.Bold,
            TextWrapping = TextWrapping.Wrap,
        };
        var body = new TextBlock { Text = UpdateRequiredText.Body(decision.Latest, current), TextWrapping = TextWrapping.Wrap };
        var update = new Button { Content = UpdateRequiredText.Primary, IsDefault = true };
        update.Classes.Add("accent");
        var export = new Button { Content = UpdateRequiredText.Secondary };
        var progress = new ProgressBar { Minimum = 0, Maximum = 100, IsVisible = false, ShowProgressText = true };
        var status = new TextBlock { TextWrapping = TextWrapping.Wrap, IsVisible = false };
        var cancel = new Button { Content = _loc["common.cancel"], IsVisible = false };
        var manual = new Button { Content = _loc["update.manual_download"], IsVisible = false };
        manual.Classes.Add("link");
        AutomationProperties.SetName(progress, UpdateRequiredText.Primary);
        AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Polite);

        var dialog = new Window
        {
            Title = UpdateRequiredText.Title,
            Width = 640,
            Height = 420,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            CanResize = false,
            CanMinimize = true,
            ShowInTaskbar = true,
            Content = new Border
            {
                Padding = new Thickness(32),
                Child = new StackPanel
                {
                    MaxWidth = 560,
                    Spacing = 18,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Children =
                    {
                        title, body, progress, status,
                        new StackPanel
                        {
                            Orientation = Orientation.Horizontal,
                            HorizontalAlignment = HorizontalAlignment.Right,
                            Spacing = 8,
                            Children = { manual, cancel, export, update },
                        },
                    },
                },
            },
        };
        AutomationProperties.SetName(dialog, UpdateRequiredText.Title);
        // Nút X / Alt+F4 ẩn modal vào khay (không bắt người dùng ở lại); ứng dụng thoát (Thoát ở khay, Setup đóng TsuFiles để
        // cập nhật) hoặc Windows tắt máy thì đóng thật. Mở lại: ActivateIfBlocked.
        dialog.Closing += (_, e) =>
        {
            if (e.CloseReason is WindowCloseReason.ApplicationShutdown or WindowCloseReason.OSShutdown)
                return;
            e.Cancel = true;
            dialog.Hide();
        };

        void Refresh()
        {
            var step = _updates.Step;
            var downloading = step == UpdateStep.Downloading;
            progress.IsVisible = downloading || step == UpdateStep.Installing;
            progress.IsIndeterminate = step == UpdateStep.Installing;
            progress.Value = _updates.DownloadPercent;
            var text = UpdateTexts.Status(_updates, _loc);
            status.Text = text;
            status.IsVisible = text is not null;
            cancel.IsVisible = downloading;
            update.IsEnabled = !_updates.IsBusy;
            export.IsEnabled = !_updates.IsBusy;
            update.Content = step is UpdateStep.Failed or UpdateStep.Cancelled ? _loc["common.retry"] : UpdateRequiredText.Primary;
            manual.IsVisible = step == UpdateStep.Failed;
        }

        void OnUpdatesChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (UpdateTexts.Affects(e.PropertyName))
                Dispatcher.UIThread.Post(Refresh);
        }

        _updates.PropertyChanged += OnUpdatesChanged;
        dialog.Closed += (_, _) => _updates.PropertyChanged -= OnUpdatesChanged;
        update.Click += async (_, _) => await UpdateNowAsync();
        cancel.Click += (_, _) => _updates.CancelUpdate();
        manual.Click += async (_, _) => await _updates.OpenManualDownload(dialog);
        export.Click += async (_, _) => await ExportAsync(dialog, status);
        UiZoom.Track(dialog);
        _dialog = dialog;
        HideOtherWindows(dialog);
        dialog.Show();
        dialog.Activate();
        update.Focus();
        Refresh();
        return dialog;
    }

    /// <summary>Đang hiện (test).</summary>
    internal Window? Dialog => _dialog;

    private static void HideOtherWindows(Window keep)
    {
        if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
            return;
        foreach (var window in desktop.Windows.ToList())
        {
            if (!ReferenceEquals(window, keep))
                window.Hide();
        }
    }

    /// <summary>
    /// "Cập nhật ngay": cập nhật một chạm (APP_INTEGRITY 2.7) qua UpdateService - Setup chạy ngầm, Scoop/winget qua trình quản
    /// lý gói; bản di động không tự cài được nên mở trang tải. GitHub chưa trả bản mới (vừa mở app) ⇒ hỏi lại trước.
    /// </summary>
    private async Task UpdateNowAsync()
    {
        if (_updates.IsBusy)
            return;
        if (_updates.LatestVersion is null)
            await _updates.CheckAsync();
        await RefreshSignedLatestAsync();
        await _updates.UpdateAsync();
    }

    /// <summary>
    /// Đọc lại bản kê (bỏ qua lịch: đã khoá thì lịch thôi kiểm cả phiên) để ca (f) so với <c>latest</c> mới nhất, không phải bản đã
    /// thấy lúc khoá - app ở khay chạy nhiều ngày, bản mới ra giữa phiên thì người dùng vẫn cập nhật được. Lần đọc vẫn qua kiểm chữ
    /// ký; không đọc được (mạng, bản kê hỏng, không còn đòi cập nhật) thì giữ giá trị cũ.
    /// </summary>
    internal async Task RefreshSignedLatestAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var fresh = await _gate.CheckAsync(Channel, Platform, _currentVersion, cancellationToken);
            if (fresh.Latest is { } latest)
                _signedLatest = latest.Text;
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            _log.LogWarning(e, "Could not re-read the version manifest before updating");
        }
    }

    /// <summary>"Xuất dữ liệu" (I6): gói cài đặt, mẫu, hồ sơ và lịch sử vào một tệp zip người dùng chọn nơi lưu.</summary>
    private async Task ExportAsync(Window owner, TextBlock status)
    {
        try
        {
            var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = UpdateRequiredText.Secondary,
                SuggestedFileName = DataExport.SuggestedName(DateTimeOffset.Now),
                DefaultExtension = "zip",
                ShowOverwritePrompt = true,
                FileTypeChoices = [new FilePickerFileType("Zip") { Patterns = ["*.zip"] }],
            });
            if (file?.TryGetLocalPath() is not { } path)
                return;
            path = Path.GetFullPath(path);
            var data = Path.TrimEndingDirectorySeparator(Path.GetFullPath(_store.Directory)) + Path.DirectorySeparatorChar;
            if (path.StartsWith(data, StringComparison.OrdinalIgnoreCase))
            {
                // Lưu vào chính thư mục dữ liệu có thể ghi đè settings.json/history.json đang xuất.
                status.Text = _loc["update.export_failed"];
                status.IsVisible = true;
                return;
            }
            // Ghi ra tệp tạm cạnh đích rồi mới thay: lỗi giữa chừng không làm mất tệp người dùng đã đồng ý ghi đè.
            var temporary = path + "." + Guid.NewGuid().ToString("N")[..8] + ".tmp";
            try
            {
                var files = DataExport.Export(_store.Directory, temporary);
                File.Move(temporary, path, overwrite: true);
                status.Text = _loc.Format("update.export_done", files.Count, path);
            }
            finally
            {
                if (File.Exists(temporary))
                    File.Delete(temporary);
            }
            status.IsVisible = true;
        }
        // Nút của modal khoá (async void): không lỗi nào được làm sập ứng dụng.
        catch (Exception e)
        {
            _log.LogWarning(e, "Could not export the user data");
            status.Text = _loc["update.export_failed"];
            status.IsVisible = true;
        }
    }
}
