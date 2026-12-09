// TsuFiles (Phase REL1 R2b, APP_INTEGRITY.md 2.6, phiếu HD9R): huy hiệu "bản cũ" - chấm than vàng (chậm 1 bản) / đỏ (≥ 2 bản)
// ở góc dưới phải biểu tượng. Mức lấy từ lượt kiểm bản kê của ForcedUpdateService (không thêm lượt mạng). Nơi hiện: khay
// (biểu tượng đã ghép + tooltip), nút thanh tác vụ của mọi cửa sổ (overlay ITaskbarList3), trong app (logo đầu thanh điều
// hướng + trang Giới thiệu). Tương phản cao ⇒ bản -hc. Tài sản: Assets/UpdateBadge (ghep-huy-hieu.mjs, README ở đó).

using System.Runtime.Versioning;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;
using TsuFiles.Core.Updates;
using TsuFiles.Platform.Windows;

namespace TsuFiles.App.Services;

public sealed partial class UpdateBadgeService : ObservableObject
{
    private const string Folder = "avares://TsuFiles/Assets/UpdateBadge/";
    private const string Plain = "avares://TsuFiles/Assets/Icons/tsufiles";

    private static readonly Dictionary<string, Bitmap> Bitmaps = [];

    private readonly ILogger<UpdateBadgeService> _log;
    private readonly HashSet<Window> _windows = [];
    private bool _started;

    public UpdateBadgeService(ILogger<UpdateBadgeService> log) => _log = log;

    /// <summary>Mức hiện tại; đổi ⇒ khay, thanh tác vụ, logo trong app đổi theo.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBadge), nameof(Label), nameof(Logo), nameof(LargeLogo))]
    private BadgeLevel _level;

    /// <summary>Windows đang bật tương phản cao (hoặc forced-colors) ⇒ bản -hc.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Logo), nameof(LargeLogo))]
    private bool _highContrast;

    public bool HasBadge => Level != BadgeLevel.None;

    /// <summary>Nhãn trợ năng nguyên văn (tooltip, tên đọc màn hình, mô tả overlay); null khi không huy hiệu.</summary>
    public string? Label => UpdateRequiredText.BadgeLabel(Level);

    /// <summary>Logo 48 px (đầu thanh điều hướng, hiện 30 px): cỡ lớn nhất dùng huy hiệu rút gọn cho huy hiệu ≤ 24 px.</summary>
    public IImage Logo => Load(AssetPath(Level, HighContrast, "48.png") ?? Plain + ".png");

    /// <summary>Logo 128 px (trang Giới thiệu, hiện 72 px).</summary>
    public IImage LargeLogo => Load(AssetPath(Level, HighContrast, "128.png") ?? Plain + ".png");

    /// <summary>Logo không huy hiệu.</summary>
    public static IImage PlainLogo => Load(Plain + ".png");

    /// <summary>Biểu tượng khay: đã ghép huy hiệu, hoặc biểu tượng thường.</summary>
    public Stream OpenTrayIcon() => AssetLoader.Open(new Uri(AssetPath(Level, HighContrast, "ico") ?? Plain + ".ico"));

    /// <summary>
    /// Đường dẫn tài sản đã ghép: <c>tsufiles-&lt;mức&gt;[-hc]-&lt;cỡ&gt;.png</c> hoặc <c>tsufiles-&lt;mức&gt;[-hc].ico</c>; null khi
    /// không huy hiệu.
    /// </summary>
    public static string? AssetPath(BadgeLevel level, bool highContrast, string kind) =>
        LevelName(level) is { } name
            ? Folder + "tsufiles-" + name + (highContrast ? "-hc" : "") + (kind == "ico" ? ".ico" : "-" + kind)
            : null;

    /// <summary>Huy hiệu rời của bộ quy ước cho overlay thanh tác vụ (<c>ico/badge-update-&lt;mức&gt;[-hc].ico</c>).</summary>
    public static string? OverlayPath(BadgeLevel level, bool highContrast) =>
        LevelName(level) is { } name ? Folder + "badge-update-" + name + (highContrast ? "-hc" : "") + ".ico" : null;

    private static string? LevelName(BadgeLevel level) => level switch
    {
        BadgeLevel.Warning => "warning",
        BadgeLevel.Critical => "critical",
        _ => null,
    };

    /// <summary>Nghe lượt kiểm cổng phiên bản, chế độ tương phản và cửa sổ mới mở (gọi một lần, trên luồng giao diện).</summary>
    public void Start(Application app, ForcedUpdateService gate)
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentNullException.ThrowIfNull(gate);
        if (_started)
            return;
        _started = true;
        if (app.PlatformSettings is { } settings)
        {
            HighContrast = settings.GetColorValues().ContrastPreference == ColorContrastPreference.High;
            settings.ColorValuesChanged += (_, values) => HighContrast = values.ContrastPreference == ColorContrastPreference.High;
        }
        gate.Checked += (_, decision) => Apply(decision);
        if (gate.Last is { } last)
            Apply(last);
        if (OperatingSystem.IsWindows())
        {
            Window.WindowOpenedEvent.AddClassHandler<Window>((window, _) =>
            {
                if (OperatingSystem.IsWindows())
                    Track(window);
            }, RoutingStrategies.Direct);
            if (app.ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime desktop)
                foreach (var window in desktop.Windows)
                    Track(window);
        }
    }

    /// <summary>
    /// Mức theo quyết định của một lượt kiểm: không có bản kê hợp lệ (lỗi mạng + đệm hết hạn) ⇒ không huy hiệu (mục 2.6 "không
    /// biết thì không báo"); đã khoá thì cổng thôi kiểm nên mức giữ tới khi cập nhật.
    /// </summary>
    public void Apply(GateDecision decision)
    {
        ArgumentNullException.ThrowIfNull(decision);
        Level = decision.Badge;
    }

    partial void OnLevelChanged(BadgeLevel value)
    {
        _log.LogInformation("Update badge: {Level}", value);
        RefreshOverlays();
    }

    partial void OnHighContrastChanged(bool value) => RefreshOverlays();

    /// <summary>
    /// Ẩn xuống khay rồi mở lại, hay Explorer khởi động lại, đều tạo nút thanh tác vụ MỚI không còn overlay: đặt lại mỗi khi
    /// Windows báo TaskbarButtonCreated (trước thông điệp đó SetOverlayIcon không có nút để gắn) và mỗi lần cửa sổ mở.
    /// </summary>
    [SupportedOSPlatform("windows")]
    private void Track(Window window)
    {
        if (!window.ShowInTaskbar)
            return;
        if (_windows.Add(window))
        {
            window.Closed += (_, _) => _windows.Remove(window);
            if (window.TryGetPlatformHandle() is { Handle: var hwnd })
                TaskbarOverlay.AllowButtonCreated(hwnd);
            Win32Properties.AddWndProcHookCallback(window, (nint _, uint message, nint _, nint _, ref bool _) =>
            {
                if (HasBadge && TaskbarOverlay.IsButtonCreated(message))
                    Dispatcher.UIThread.Post(() => SetOverlay(window));
                return 0;
            });
        }
        if (HasBadge)
            SetOverlay(window);
    }

    private void RefreshOverlays()
    {
        if (!OperatingSystem.IsWindows())
            return;
        foreach (var window in _windows.ToList())
            SetOverlay(window);
    }

    [SupportedOSPlatform("windows")]
    private void SetOverlay(Window window)
    {
        if (window.TryGetPlatformHandle() is not { Handle: var hwnd and not 0 })
            return;
        byte[]? ico = null;
        if (OverlayPath(Level, HighContrast) is { } path)
        {
            using var stream = AssetLoader.Open(new Uri(path));
            using var copy = new MemoryStream();
            stream.CopyTo(copy);
            ico = copy.ToArray();
        }
        if (!TaskbarOverlay.Set(hwnd, ico, Label))
            _log.LogDebug("Taskbar overlay not set on {Window}", window.GetType().Name);
    }

    private static Bitmap Load(string uri)
    {
        lock (Bitmaps)
        {
            if (Bitmaps.TryGetValue(uri, out var bitmap))
                return bitmap;
            using var stream = AssetLoader.Open(new Uri(uri));
            return Bitmaps[uri] = new Bitmap(stream);
        }
    }
}
