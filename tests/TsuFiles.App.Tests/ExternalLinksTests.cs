// TsuFiles (REL1 R2d, phiếu HD-0103): modal xác nhận trước mọi lối ra ngoài ứng dụng (mẫu MO_NGOAI_APP.md mục 3
// điểm 9): (a) bấm lối ra ⇒ modal hiện, chưa mở; (b) Huỷ/Esc/đóng cửa sổ ⇒ không mở; (c) "Mở" ⇒ mở đúng một lần chuỗi đã
// tuần tự hoá lại; URL ngoài danh sách trắng ⇒ không modal, không mở. Bảng ca (d) ở TsuFiles.Core.Tests/LinkPolicyTests.
// Kiểm tĩnh: không còn chỗ nào khác của mã nguồn mở URL (Launcher, NavigateUri, Process.Start một URL).

using System.Text.RegularExpressions;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using TsuFiles.App.Services;
using TsuFiles.App.Views;

namespace TsuFiles.App.Tests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class ExternalLinksCollection
{
    public const string Name = "ExternalLinks";
}

/// <summary>Thay trình mở URL và ghi lại modal đã hiện; trả lại như cũ khi Dispose.</summary>
internal sealed class LinkProbe : IDisposable
{
    private readonly Func<Uri, bool> _opener = ExternalLinks.Opener;

    public LinkProbe()
    {
        ExternalLinks.Opener = uri =>
        {
            Opened.Add(uri.AbsoluteUri);
            return true;
        };
        ExternalLinks.DialogShown += OnShown;
    }

    public List<string> Opened { get; } = [];

    public List<OpenExternalWindow> Shown { get; } = [];

    private void OnShown(OpenExternalWindow window) => Shown.Add(window);

    public void Dispose()
    {
        ExternalLinks.DialogShown -= OnShown;
        ExternalLinks.Opener = _opener;
        foreach (var window in Shown.Where(w => w.IsVisible))
            window.Close();
    }
}

[Collection(ExternalLinksCollection.Name)]
public partial class ExternalLinksTests
{
    private const string Raw = "HTTPS://TSUMIND.COM/projects?app=tsufiles";
    private const string Reserialised = "https://tsumind.com/projects?app=tsufiles";

    private static (Task<bool> Task, OpenExternalWindow Dialog) Ask(LinkProbe links, string url = Raw)
    {
        TestServices.EnsureInitialized("vi");
        var task = ExternalLinks.OpenAsync(url, ExternalLinks.Home);
        Dispatcher.UIThread.RunJobs();
        return (task, Assert.Single(links.Shown));
    }

    [AvaloniaFact]
    public void A_way_out_shows_the_confirmation_first_and_opens_nothing_yet()
    {
        using var links = new LinkProbe();
        var (task, dialog) = Ask(links);

        Assert.False(task.IsCompleted);
        Assert.Empty(links.Opened);
        Assert.True(dialog.IsVisible);
        Assert.Equal("Mở trang chủ trên tsumind.com?", dialog.FindControl<TextBlock>("TitleText")!.Text);
        Assert.Equal("Mở trang chủ", dialog.OpenAction.Content);
        Assert.Equal("Huỷ", dialog.CancelAction.Content);
        Assert.Contains(Reserialised, dialog.FindControl<SelectableTextBlock>("AddressText")!.Inlines!.Text);
        // Focus mặc định ở Huỷ; không có "Đừng hỏi lại".
        Assert.Same(dialog.CancelAction, dialog.FocusManager?.GetFocusedElement());
        Assert.Empty(Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(dialog).OfType<CheckBox>());
    }

    [AvaloniaFact]
    public void Cancel_opens_nothing()
    {
        using var links = new LinkProbe();
        var (task, dialog) = Ask(links);

        dialog.CancelAction.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Assert.True(task.IsCompletedSuccessfully);
        Assert.False(task.Result);
        Assert.Empty(links.Opened);
    }

    [AvaloniaFact]
    public void Escape_opens_nothing()
    {
        using var links = new LinkProbe();
        var (task, dialog) = Ask(links);

        dialog.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        Dispatcher.UIThread.RunJobs();

        Assert.True(task.IsCompletedSuccessfully);
        Assert.False(task.Result);
        Assert.Empty(links.Opened);
    }

    [AvaloniaFact]
    public void Enter_on_the_default_focus_opens_nothing()
    {
        using var links = new LinkProbe();
        var (task, dialog) = Ask(links);

        dialog.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        Dispatcher.UIThread.RunJobs();

        // Enter bấm nút đang có focus (Huỷ): modal đóng, không mở gì.
        Assert.True(task.IsCompletedSuccessfully);
        Assert.False(task.Result);
        Assert.Empty(links.Opened);
    }

    [AvaloniaFact]
    public void Closing_the_window_opens_nothing()
    {
        using var links = new LinkProbe();
        var (task, dialog) = Ask(links);

        dialog.Close();
        Dispatcher.UIThread.RunJobs();

        Assert.True(task.IsCompletedSuccessfully);
        Assert.False(task.Result);
        Assert.Empty(links.Opened);
    }

    [AvaloniaFact]
    public void Open_opens_once_the_reserialised_address()
    {
        using var links = new LinkProbe();
        var (task, dialog) = Ask(links);

        dialog.OpenAction.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Assert.True(task.IsCompletedSuccessfully);
        Assert.True(task.Result);
        Assert.Equal([Reserialised], links.Opened);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void Asked_from_a_button_the_dialog_sits_on_its_window_and_gives_the_focus_back(bool open)
    {
        TestServices.EnsureInitialized("vi");
        using var links = new LinkProbe();
        var button = new Button { Content = "x" };
        var window = new Window { Content = button };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var task = ExternalLinks.OpenAsync(Raw, ExternalLinks.Home, button);
        Dispatcher.UIThread.RunJobs();
        var dialog = Assert.Single(links.Shown);
        Assert.Same(window, dialog.Owner);
        Assert.Empty(links.Opened);

        (open ? dialog.OpenAction : dialog.CancelAction).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        Assert.True(task.IsCompletedSuccessfully);
        Assert.Equal(open, task.Result);
        Assert.Equal(open ? [Reserialised] : [], links.Opened);
        Assert.Same(button, window.FocusManager?.GetFocusedElement());
        window.Close();
    }

    /// <summary>Hệ không nhận tiền (ADR-0047 bộ quy ước): gộp upstream không được đưa kênh nhận tiền của dự án gốc trở lại.</summary>
    [Fact]
    public void No_way_to_give_money_comes_back_from_upstream()
    {
        var root = TestPaths.RepoRoot;
        Assert.False(File.Exists(Path.Combine(root, ".github/FUNDING.yml")));
        var readme = File.ReadAllText(Path.Combine(root, "README.md"));
        foreach (var old in new[] { "sponsors/KnifeLemon", "patreon.com/KnifeLemon", "ko-fi.com/knifelemon", "paypal.me/knifelemon",
                     "fairy.hada.io" })
            Assert.DoesNotContain(old, readme, StringComparison.OrdinalIgnoreCase);
    }

    [AvaloniaFact]
    public void A_second_click_while_asking_does_not_stack_another_dialog()
    {
        using var links = new LinkProbe();
        var (first, dialog) = Ask(links);

        var second = ExternalLinks.OpenAsync(Raw, ExternalLinks.Home);
        Dispatcher.UIThread.RunJobs();
        Assert.True(second.IsCompletedSuccessfully);
        Assert.False(second.Result);
        Assert.Single(links.Shown);

        dialog.OpenAction.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        Assert.True(first.Result);
        Assert.Equal([Reserialised], links.Opened);
    }

    [AvaloniaTheory]
    [InlineData("https://tsumind.com.evil.vn/")]
    [InlineData("http://tsumind.com/")]
    [InlineData("javascript:alert(1)")]
    [InlineData("https://github.com/KnifeLemon/Filee")]
    public void A_link_outside_the_allowlist_gets_no_dialog_and_is_not_opened(string url)
    {
        TestServices.EnsureInitialized("vi");
        using var links = new LinkProbe();

        var task = ExternalLinks.OpenAsync(url, ExternalLinks.Link);
        Dispatcher.UIThread.RunJobs();

        Assert.True(task.IsCompletedSuccessfully);
        Assert.False(task.Result);
        Assert.Empty(links.Shown);
        Assert.Empty(links.Opened);
    }

    [AvaloniaFact]
    public void Every_destination_has_its_words()
    {
        TestServices.EnsureInitialized("vi");
        var loc = AppHost.Get<Core.Localization.ILocalizer>();
        foreach (var key in typeof(ExternalLinks).GetFields().Where(f => f.IsLiteral).Select(f => (string)f.GetRawConstantValue()!))
            Assert.NotEqual(key, loc[key]);
    }

    /// <summary>Mọi cách mở URL của nền tảng; chỉ Services/ExternalLinks.cs được dùng.</summary>
    [GeneratedRegex(@"LaunchUriAsync|LaunchFileAsync|NavigateUri|\.Launcher\b|ProcessStartInfo\(\s*(?:[^,)]*(?:url|uri|Url|Uri|http)|""https?:)")]
    private static partial Regex Opening();

    [Fact]
    public void Nothing_else_in_the_source_opens_a_link()
    {
        var src = Path.Combine(TestPaths.RepoRoot, "src");
        var sep = Path.DirectorySeparatorChar;
        var offenders = Directory.EnumerateFiles(src, "*.*", SearchOption.AllDirectories)
            .Where(f => f.EndsWith(".cs", StringComparison.Ordinal) || f.EndsWith(".axaml", StringComparison.Ordinal))
            .Where(f => !f.Contains($"{sep}obj{sep}", StringComparison.Ordinal) && !f.Contains($"{sep}bin{sep}", StringComparison.Ordinal))
            .Where(f => !f.EndsWith($"Services{sep}ExternalLinks.cs", StringComparison.Ordinal))
            .SelectMany(f => File.ReadLines(f).Select((line, i) => (File: Path.GetRelativePath(src, f), Line: i + 1, Text: line)))
            .Where(l => !l.Text.TrimStart().StartsWith("//", StringComparison.Ordinal) && Opening().IsMatch(l.Text))
            .Select(l => $"{l.File}:{l.Line}: {l.Text.Trim()}")
            .ToArray();
        Assert.Empty(offenders);
    }
}
