// TsuFiles (Phase REL1 R2b, APP_INTEGRITY.md 2.6): mức huy hiệu theo quyết định cổng phiên bản, đủ tài sản cho mọi mức và chế
// độ tương phản cao, logo trong app đổi theo. Đếm k từ recent của bản kê có chữ ký: tests/TsuFiles.Core.Tests/ManifestGateTests.cs.

using Avalonia.Headless.XUnit;
using Avalonia.Platform;
using Microsoft.Extensions.Logging.Abstractions;
using TsuFiles.App.Services;
using TsuFiles.Core.Updates;

namespace TsuFiles.App.Tests;

public sealed class UpdateBadgeServiceTests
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
                foreach (var kind in new[] { "ico", "64.png", "128.png" })
                    Assert.True(AssetLoader.Exists(new Uri(UpdateBadgeService.AssetPath(level, hc, kind)!)), $"{level} {hc} {kind}");
                Assert.True(AssetLoader.Exists(new Uri(UpdateBadgeService.OverlayPath(level, hc)!)), $"overlay {level} {hc}");
            }
        }
        Assert.Null(UpdateBadgeService.AssetPath(BadgeLevel.None, false, "ico"));
        Assert.Null(UpdateBadgeService.OverlayPath(BadgeLevel.None, true));
        Assert.EndsWith("UpdateBadge/tsufiles-critical-hc-64.png", UpdateBadgeService.AssetPath(BadgeLevel.Critical, true, "64.png"));
        Assert.EndsWith("UpdateBadge/badge-update-warning.ico", UpdateBadgeService.OverlayPath(BadgeLevel.Warning, false));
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
}
