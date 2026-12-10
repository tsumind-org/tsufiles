// TsuFiles (Phase REL1 R2b, APP_INTEGRITY.md 2.6): mức huy hiệu theo quyết định cổng phiên bản, đủ tài sản cho mọi mức và chế
// độ tương phản cao, logo trong app đổi theo. Đếm k từ recent của bản kê có chữ ký: tests/TsuFiles.Core.Tests/ManifestGateTests.cs.

using System.Text.RegularExpressions;
using Avalonia.Headless.XUnit;
using Avalonia.Platform;
using Microsoft.Extensions.Logging.Abstractions;
using TsuFiles.App.Services;
using TsuFiles.Core.Updates;

namespace TsuFiles.App.Tests;

public sealed partial class UpdateBadgeServiceTests
{
    private static GateDecision Decision(GateStatus status, int behind) =>
        new(status, ReleaseVersion.TryParse("26.12.0901"), status == GateStatus.UpdateRequired ? ReleaseVersion.TryParse("26.12.2001") : null,
            null, behind, null, false);

    [Theory]
    [InlineData(GateStatus.Ok, 0, BadgeLevel.None)]
    [InlineData(GateStatus.UpdateRequired, 1, BadgeLevel.Warning)]
    [InlineData(GateStatus.UpdateRequired, 2, BadgeLevel.Critical)]
    [InlineData(GateStatus.UpdateRequired, 5, BadgeLevel.Critical)]
    [InlineData(GateStatus.Unknown, 0, BadgeLevel.None)]
    [InlineData(GateStatus.NotApplicable, 0, BadgeLevel.None)]
    public void The_level_follows_the_gate_decision(GateStatus status, int behind, BadgeLevel expected)
    {
        var badge = new UpdateBadgeService(NullLogger<UpdateBadgeService>.Instance);
        badge.Apply(Decision(GateStatus.UpdateRequired, 3)); // đang đỏ: mọi quyết định sau đều thay hẳn
        badge.Apply(Decision(status, behind));
        Assert.Equal(expected, badge.Level);
        Assert.Equal(UpdateRequiredText.BadgeLabel(expected), badge.Label);
        Assert.Equal(expected != BadgeLevel.None, badge.HasBadge);
    }

    [AvaloniaFact]
    public void Every_level_and_contrast_mode_has_its_assets()
    {
        TestServices.EnsureInitialized("vi");
        foreach (var level in new[] { BadgeLevel.Warning, BadgeLevel.Critical })
        {
            foreach (var hc in new[] { false, true })
            {
                foreach (var kind in new[] { "ico", "48.png", "128.png" })
                    Assert.True(AssetLoader.Exists(new Uri(UpdateBadgeService.AssetPath(level, hc, kind)!)), $"{level} {hc} {kind}");
                Assert.True(AssetLoader.Exists(new Uri(UpdateBadgeService.OverlayPath(level, hc)!)), $"overlay {level} {hc}");
            }
        }
        Assert.Null(UpdateBadgeService.AssetPath(BadgeLevel.None, false, "ico"));
        Assert.Null(UpdateBadgeService.OverlayPath(BadgeLevel.None, true));
        Assert.EndsWith("UpdateBadge/tsufiles-critical-hc-48.png", UpdateBadgeService.AssetPath(BadgeLevel.Critical, true, "48.png"));
        Assert.EndsWith("UpdateBadge/badge-update-warning.ico", UpdateBadgeService.OverlayPath(BadgeLevel.Warning, false));
    }

    [AvaloniaTheory]
    [InlineData(BadgeLevel.None, false, "Icons/tsufiles.ico")]
    [InlineData(BadgeLevel.None, true, "Icons/tsufiles.ico")]
    [InlineData(BadgeLevel.Warning, false, "UpdateBadge/tsufiles-warning.ico")]
    [InlineData(BadgeLevel.Warning, true, "UpdateBadge/tsufiles-warning-hc.ico")]
    [InlineData(BadgeLevel.Critical, false, "UpdateBadge/tsufiles-critical.ico")]
    [InlineData(BadgeLevel.Critical, true, "UpdateBadge/tsufiles-critical-hc.ico")]
    public void The_tray_icon_is_the_file_of_the_level(BadgeLevel level, bool highContrast, string expected)
    {
        TestServices.EnsureInitialized("vi");
        var badge = new UpdateBadgeService(NullLogger<UpdateBadgeService>.Instance) { Level = level, HighContrast = highContrast };
        using var icon = badge.OpenTrayIcon();
        using var file = AssetLoader.Open(new Uri("avares://TsuFiles/Assets/" + expected));
        Assert.Equal(Bytes(file), Bytes(icon));
    }

    private static byte[] Bytes(Stream stream)
    {
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    [AvaloniaFact]
    public void The_in_app_logo_changes_with_the_level_and_contrast()
    {
        TestServices.EnsureInitialized("vi");
        var badge = new UpdateBadgeService(NullLogger<UpdateBadgeService>.Instance);
        var changed = new List<string?>();
        badge.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        var plain = badge.Logo;

        badge.Level = BadgeLevel.Warning;
        var warning = badge.Logo;
        Assert.NotSame(plain, warning);
        Assert.Contains(nameof(UpdateBadgeService.Logo), changed);
        Assert.Contains(nameof(UpdateBadgeService.LargeLogo), changed);

        changed.Clear();
        badge.HighContrast = true;
        Assert.NotSame(warning, badge.Logo);
        Assert.Contains(nameof(UpdateBadgeService.Logo), changed);

        badge.Level = BadgeLevel.None;
        Assert.Same(plain, badge.Logo); // gỡ huy hiệu ngay khi k = 0
    }

    /// <summary>
    /// Logo 512 px hiện ở 20-72 px: chế độ mặc định (song tuyến, không mipmap) làm nét mảnh lốm đốm trên Windows thật (REL1 R4).
    /// </summary>
    [Fact]
    public void Every_logo_image_is_scaled_with_high_quality()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "TsuFiles.slnx")))
            root = root.Parent;
        var views = Path.Combine(root!.FullName, "src", "TsuFiles.App", "Views");
        var logos = Directory.EnumerateFiles(views, "*.axaml", SearchOption.AllDirectories)
            .SelectMany(file => LogoImage().Matches(File.ReadAllText(file)).Select(m => (File: Path.GetFileName(file), m.Value)))
            .ToList();
        Assert.True(logos.Count >= 8, $"Chỉ thấy {logos.Count} logo");
        Assert.All(logos, logo => Assert.Contains("RenderOptions.BitmapInterpolationMode=\"HighQuality\"", logo.Value, StringComparison.Ordinal));
    }

    [GeneratedRegex("""<Image\s[^>]*Source="(avares://TsuFiles/Assets/Icons/tsufiles\.png|\{Binding (Badge\.)?Logo\})"[^>]*>""")]
    private static partial Regex LogoImage();
}
