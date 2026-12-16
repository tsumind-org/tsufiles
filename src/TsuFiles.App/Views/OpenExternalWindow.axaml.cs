using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Interactivity;
using Avalonia.Media;
using TsuFiles.App.Services;
using TsuFiles.Core;
using TsuFiles.Core.Localization;

namespace TsuFiles.App.Views;

/// <summary>
/// Modal xác nhận trước khi rời ứng dụng (mẫu UNG_HO_VA_MO_NGOAI_APP.md mục 3). Đóng với <see cref="Confirmed"/> = true chỉ khi
/// người dùng bấm "Mở {đích}"; Huỷ, Esc và nút đóng cửa sổ đều là Huỷ. Không tự mở gì: <see cref="ExternalLinks"/> mở sau đó.
/// </summary>
public partial class OpenExternalWindow : Window
{
    public OpenExternalWindow()
    {
        InitializeComponent();
        Motion.Track(this);
        UiZoom.Track(this);
        // Focus mặc định ở Huỷ (chống bấm nhầm): Enter ngay khi modal hiện = Huỷ.
        Opened += (_, _) => CancelButton.Focus();
    }

    /// <param name="uri">Đã qua <see cref="Core.Links.LinkPolicy"/>; địa chỉ hiển thị là chuỗi sẽ được mở.</param>
    /// <param name="destinationKey">Khoá chuỗi của đích, vd. <c>link.dest.support</c> ("trang đồng hành").</param>
    public OpenExternalWindow(ILocalizer loc, Uri uri, string destinationKey) : this()
    {
        Uri = uri;
        var destination = loc[destinationKey];
        var title = loc.Format("link.title", destination, uri.Host);
        TitleText.Text = title;
        DescriptionText.Text = loc.Format("link.description", ForkDefaults.DisplayName);
        OpenButton.Content = loc.Format("link.open", destination);
        CancelButton.Content = loc["link.cancel"];

        var address = uri.AbsoluteUri;
        var hostAt = address.IndexOf(uri.Host, StringComparison.OrdinalIgnoreCase);
        AddressText.Inlines = hostAt < 0
            ? [new Run(address)]
            : [new Run(address[..hostAt]), new Run(address.Substring(hostAt, uri.Host.Length)) { FontWeight = FontWeight.Bold },
                new Run(address[(hostAt + uri.Host.Length)..])];

        // Trợ năng: nhãn = tiêu đề, mô tả = câu mô tả + địa chỉ.
        AutomationProperties.SetName(this, title);
        AutomationProperties.SetHelpText(this, DescriptionText.Text + " " + address);
    }

    /// <summary>Địa chỉ sẽ mở nếu người dùng đồng ý.</summary>
    public Uri? Uri { get; }

    /// <summary>Người dùng bấm "Mở {đích}".</summary>
    public bool Confirmed { get; private set; }

    internal Button OpenAction => OpenButton;

    internal Button CancelAction => CancelButton;

    private void OnOpen(object? sender, RoutedEventArgs e)
    {
        Confirmed = true;
        Close(true);
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(false);
}
