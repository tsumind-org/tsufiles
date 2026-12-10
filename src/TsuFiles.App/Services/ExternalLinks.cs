// TsuFiles (REL1 R2d, phiếu HD-0103): CHỖ DUY NHẤT của ứng dụng mở trình duyệt (bộ quy ước PRODUCT_POLICY 3.9, ADR-0030).
// Mọi lối ra ngoài (Giới thiệu, Ủng hộ, góp ý, đề nghị định dạng, trang phông, tải thủ công, liên kết trong ghi chú) gọi
// OpenAsync: URL qua danh sách trắng (Core/Links/LinkPolicy) rồi modal xác nhận (Views/OpenExternalWindow), và chỉ khi người
// dùng bấm "Mở" mới mở chuỗi đã tuần tự hoá lại (uri.AbsoluteUri). URL bị từ chối: không modal, không mở, một dòng log cục bộ
// chỉ gồm scheme + máy chủ. Test ExternalLinksTests kiểm tĩnh không còn Launcher/NavigateUri/Process.Start URL ở nơi khác.

using System.ComponentModel;
using System.Diagnostics;
using Avalonia.Controls;
using Microsoft.Extensions.Logging;
using TsuFiles.App.Views;
using TsuFiles.Core.Links;
using TsuFiles.Core.Localization;

namespace TsuFiles.App.Services;

public static class ExternalLinks
{
    /// <summary>Đích hiển thị trong modal ("Mở {đích} trên {miền}?"): khoá chuỗi <c>link.dest.*</c>.</summary>
    public const string Home = "link.dest.home";
    public const string Product = "link.dest.product";
    public const string Source = "link.dest.source";
    public const string Support = "link.dest.support";
    public const string Issue = "link.dest.issue";
    public const string RequestFormat = "link.dest.format_request";
    public const string Fonts = "link.dest.fonts";
    public const string Privacy = "link.dest.privacy";
    public const string Download = "link.dest.download";
    public const string Link = "link.dest.link";

    /// <summary>Mở đúng chuỗi đã kiểm bằng trình duyệt mặc định. Test thay để đếm số lần mở mà không mở thật.</summary>
    internal static Func<Uri, bool> Opener { get; set; } = OpenInBrowser;

    /// <summary>Modal đang chờ trả lời: một lần bấm nữa (thẻ góc màn hình, luồng cập nhật) không chồng thêm modal.</summary>
    private static OpenExternalWindow? _asking;

    /// <summary>Báo cho test khi modal vừa hiện (chưa mở gì).</summary>
    internal static event Action<OpenExternalWindow>? DialogShown;

    /// <summary>
    /// Hỏi rồi mở <paramref name="url"/>. Trả true khi đã mở. <paramref name="origin"/>: nút người dùng vừa bấm - modal nằm
    /// trên cửa sổ của nút đó và trả focus về nút khi đóng; null (thẻ thông báo góc màn hình, luồng cập nhật) thì modal tự
    /// đứng giữa màn hình, nổi trên cùng.
    /// </summary>
    public static async Task<bool> OpenAsync(string? url, string destinationKey, Control? origin = null)
    {
        if (!LinkPolicy.TryAllow(url, out var uri))
        {
            Log()?.LogWarning("Refused to open a link outside the allowlist: {Link}", LinkPolicy.LogLabel(url));
            return false;
        }

        if (_asking is { } waiting)
        {
            waiting.Activate();
            return false;
        }
        var dialog = new OpenExternalWindow(AppHost.Get<ILocalizer>(), uri, destinationKey);
        _asking = dialog;
        dialog.Closed += (_, _) => _asking = null;
        dialog.Opened += (_, _) => DialogShown?.Invoke(dialog);
        var owner = origin is null ? null : TopLevel.GetTopLevel(origin) as Window;
        bool confirmed;
        if (owner is { IsVisible: true })
        {
            confirmed = await dialog.ShowDialog<bool>(owner);
        }
        else
        {
            dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            dialog.Topmost = true;
            var closed = new TaskCompletionSource<bool>();
            dialog.Closed += (_, _) => closed.TrySetResult(dialog.Confirmed);
            dialog.Show();
            dialog.Activate();
            confirmed = await closed.Task;
        }
        origin?.Focus();
        return confirmed && Opener(uri);
    }

    private static bool OpenInBrowser(Uri uri)
    {
        try
        {
            // Chuỗi tuần tự hoá lại từ đối tượng đã phân tích, không phải chuỗi gốc (mẫu mục 3 điểm 5).
            using var _ = Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
            return true;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            Log()?.LogWarning(ex, "Could not open the browser for {Link}", LinkPolicy.LogLabel(uri.AbsoluteUri));
            return false;
        }
    }

    private static ILogger? Log()
    {
        try
        {
            return AppHost.Get<ILoggerFactory>().CreateLogger(typeof(ExternalLinks));
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }
}
