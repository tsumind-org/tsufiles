using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using TsuFiles.App.Services;
using TsuFiles.Core;
using TsuFiles.Core.Localization;

namespace TsuFiles.App.Views;

/// <summary>
/// "Mời tác giả ly cà phê": ba đoạn nguyên văn của mẫu, "Mở trang đồng hành" và "Đóng". Nút chính mở modal xác nhận đè lên cửa sổ
/// này (hai lớp modal là có chủ đích: lớp thứ hai nói rõ ứng dụng sắp rời sang trình duyệt); mở xong thì cửa sổ này đóng,
/// Huỷ thì người dùng quay lại đây.
/// </summary>
public partial class SupportWindow : Window
{
    public SupportWindow()
    {
        InitializeComponent();
        Motion.Track(this);
        UiZoom.Track(this);
        Opened += (_, _) => CloseButton.Focus();
    }

    public static SupportWindow Create(ILocalizer loc)
    {
        var window = new SupportWindow();
        var name = ForkDefaults.DisplayName;
        window.TitleText.Text = loc["support.title"];
        window.Paragraph1.Text = loc.Format("support.text1", name);
        window.Paragraph2.Text = loc.Format("support.text2", name);
        window.Paragraph3.Text = loc["support.text3"];
        window.OpenButton.Content = loc["support.open"];
        window.CloseButton.Content = loc["common.close"];
        AutomationProperties.SetName(window, window.TitleText.Text);
        return window;
    }

    /// <summary>Đích duy nhất của nút chính (không kèm tham số nào ngoài app=).</summary>
    public static string Destination => ForkDefaults.SupportPageUrl;

    internal Button OpenAction => OpenButton;

    internal Button CloseAction => CloseButton;

    internal IEnumerable<string> Texts => [TitleText.Text ?? "", Paragraph1.Text ?? "", Paragraph2.Text ?? "", Paragraph3.Text ?? ""];

    /// <summary>Mở modal "Mời tác giả ly cà phê" trên cửa sổ của nút <paramref name="origin"/>; trả focus về nút khi đóng.</summary>
    public static async Task ShowFromAsync(Control origin)
    {
        var window = Create(AppHost.Get<ILocalizer>());
        if (TopLevel.GetTopLevel(origin) is Window { IsVisible: true } owner)
        {
            await window.ShowDialog(owner);
            origin.Focus();
        }
        else
        {
            window.Closed += (_, _) => origin.Focus();
            window.Show();
        }
    }

    private async void OnOpen(object? sender, RoutedEventArgs e)
    {
        if (await ExternalLinks.OpenAsync(Destination, ExternalLinks.Support, OpenButton))
            Close();
    }

    private void OnClose(object? sender, RoutedEventArgs e) => Close();
}
