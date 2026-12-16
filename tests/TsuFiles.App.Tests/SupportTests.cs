// TsuFiles (REL1 R2d, phiếu HD-0103): nút "Đồng hành" và modal "Mời tác giả ly cà phê" (bộ quy ước PRODUCT_POLICY 3.7, ADR-0030).
// Nội dung modal so NGUYÊN VĂN với mẫu .standards/docs/templates/UNG_HO_VA_MO_NGOAI_APP.md mục 2; đích duy nhất là
// https://tsumind.com/ung-ho?app=tsufiles. Ca (e) của mẫu (bản dựng play/appstore không có nút) không áp: TsuFiles chỉ phát
// hành bản Windows tải trực tiếp, winget và Scoop - các kênh đều "Có" nút theo PRODUCT_POLICY 3 điểm 4.

using System.Text.RegularExpressions;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using TsuFiles.App.Services;
using TsuFiles.App.Views;
using TsuFiles.Core;
using TsuFiles.Core.Localization;

namespace TsuFiles.App.Tests;

[Collection(ExternalLinksCollection.Name)]
public partial class SupportTests
{
    private static string Template => File.ReadAllText(Path.Combine(TestPaths.RepoRoot, ".standards/docs/templates/UNG_HO_VA_MO_NGOAI_APP.md"));

    /// <summary>Chuỗi cột "Chuỗi" của một dòng bảng mục 2 trong mẫu, {ten} thay bằng TsuFiles.</summary>
    private static string Row(string part)
    {
        var match = Regex.Match(Template, $@"^\| {Regex.Escape(part)} \| (.+?) \|\s*$", RegexOptions.Multiline);
        Assert.True(match.Success, $"Mẫu không còn dòng '{part}'");
        return match.Groups[1].Value.Replace("{ten}", ForkDefaults.DisplayName);
    }

    [AvaloniaFact]
    public void The_support_dialog_says_exactly_what_the_template_says()
    {
        TestServices.EnsureInitialized("vi");
        var window = SupportWindow.Create(AppHost.Get<ILocalizer>());

        Assert.Equal(
            [Row("Tiêu đề"), Row("Thân, đoạn 1"), Row("Thân, đoạn 2"), Row("Thân, đoạn 3")],
            window.Texts.ToArray());
        Assert.Equal(Row("Nút chính"), window.OpenAction.Content);
        Assert.Equal(Row("Nút phụ"), window.CloseAction.Content);
    }

    [Fact]
    public void The_only_destination_is_the_ecosystem_support_page_with_the_app_slug()
    {
        Assert.Equal("https://tsumind.com/ung-ho?app=tsufiles", SupportWindow.Destination);
        Assert.True(Core.Links.LinkPolicy.TryAllow(SupportWindow.Destination, out var uri));
        Assert.Equal("app=tsufiles", uri.Query.TrimStart('?'));
    }

    [AvaloniaFact]
    public void Open_asks_on_top_of_the_support_dialog_and_only_then_opens()
    {
        TestServices.EnsureInitialized("vi");
        using var links = new LinkProbe();
        var window = SupportWindow.Create(AppHost.Get<ILocalizer>());
        window.Show();
        Dispatcher.UIThread.RunJobs();

        window.OpenAction.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        var confirm = Assert.Single(links.Shown);
        Assert.Equal(SupportWindow.Destination, confirm.Uri!.AbsoluteUri);
        Assert.Same(window, confirm.Owner);
        Assert.Empty(links.Opened);

        confirm.OpenAction.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        Assert.Equal([SupportWindow.Destination], links.Opened);
        Assert.False(window.IsVisible);
    }

    [Fact]
    public void The_support_button_is_only_in_settings_and_about()
    {
        var app = Path.Combine(TestPaths.RepoRoot, "src/TsuFiles.App");
        var users = Directory.EnumerateFiles(app, "*.*", SearchOption.AllDirectories)
            .Where(f => (f.EndsWith(".axaml", StringComparison.Ordinal) || f.EndsWith(".cs", StringComparison.Ordinal))
                        && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                        && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Where(f => File.ReadAllText(f).Contains("SupportWindow.ShowFromAsync", StringComparison.Ordinal))
            .Select(f => Path.GetRelativePath(app, f).Replace('\\', '/'))
            .Order(StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(["Views/Pages/AboutPage.axaml.cs", "Views/Pages/GeneralPage.axaml.cs"], users);
    }

    [Fact]
    public void The_interface_no_longer_says_ung_ho_for_giving_money()
    {
        var vi = File.ReadAllText(Path.Combine(TestPaths.RepoRoot, "src/TsuFiles.App/Assets/i18n/vi.json"));
        Assert.DoesNotContain("Ủng hộ", vi, StringComparison.Ordinal);
        Assert.DoesNotContain("ủng hộ", vi, StringComparison.Ordinal);
        foreach (var page in Directory.EnumerateFiles(Path.Combine(TestPaths.RepoRoot, "website/src/pages"), "*.astro"))
            Assert.DoesNotContain("Ủng hộ", File.ReadAllText(page).Replace("(ủng hộ tự nguyện)", "", StringComparison.Ordinal), StringComparison.Ordinal);
    }

    [Fact]
    public void No_funding_link_points_elsewhere_than_the_ecosystem_support_page()
    {
        var root = TestPaths.RepoRoot;
        foreach (var file in new[] { ".github/FUNDING.yml", "README.md" })
        {
            var text = File.ReadAllText(Path.Combine(root, file));
            foreach (var old in new[] { "sponsors/KnifeLemon", "patreon.com/KnifeLemon", "ko-fi.com/knifelemon", "paypal.me/knifelemon",
                         "fairy.hada.io" })
                Assert.DoesNotContain(old, text, StringComparison.OrdinalIgnoreCase);
        }
        Assert.Contains(ForkDefaults.SupportPageUrl, File.ReadAllText(Path.Combine(root, ".github/FUNDING.yml")));
    }
}
