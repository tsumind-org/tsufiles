// TsuFiles: Phase REL1 R0 (phiếu 20261117-V1, bộ quy ước VERSIONING.md 2.4 điểm 2). Chứng minh trình cập nhật ĐÃ CÀI ở máy người
// dùng (2.4.0-vn.1 và 2.4.1-vn.1) nhận bản phát hành đầu tiên theo khuôn YY.M.DDNN:
//  - thẻ v26.M.DDNN được coi là MỚI HƠN 2.4.x (IsNewer/TryParse);
//  - trong bộ tệp của Release (khuôn mới tsufiles_<ver>_windows-x64-*, tệp gộp SHA256SUMS.txt, cộng bộ tên cũ) nó chọn đúng
//    bộ tên cũ tsudev-files-<ver>-win-Setup.exe + tsudev-files-<ver>-SHA256SUMS.txt (FindFiles);
//  - tên bộ cài qua được bước kiểm "phiên bản trong tên tệp mới hơn bản đang chạy" sau khi kiểm chữ ký (VersionInName).
// Lớp Legacy241 dưới đây là bản chép NGUYÊN VĂN (chỉ đổi khai báo lớp) các hàm đó ở thẻ v2.4.1-vn.1
// (src/TsuFiles.App/Services/UpdateService.cs, dòng 570-579, 771-804, 1278-1295); ở thẻ v2.4.0-vn.1
// (src/Filee.App/Services/UpdateService.cs) IsNewer/TryParse/Normalize và FindFiles giống từng ký tự, chỉ regex tên tệp thiếu
// nhánh "tsufiles" (Legacy240NameRegex). Không sửa bản chép: nó là mã đã nằm trên máy người dùng.

using System.Text.Json;
using System.Text.RegularExpressions;
using TsuFiles.App.Services;
using TsuFiles.Core;

namespace TsuFiles.App.Tests;

public sealed partial class LegacyUpdaterCompatTests
{
    // Phiên bản bản đã cài báo ra (InformationalVersion bỏ phần sau '+'): -Version lấy từ thẻ ("2.4.1-vn.1"), bản tự dựng là <Version>.
    public static TheoryData<string> InstalledVersions => ["2.4.0", "2.4.0-vn.1", "2.4.1", "2.4.1-vn.1"];

    // Ca biên của khuôn: tháng một chữ số, ngày 01, số thứ tự 01 và 99.
    private static readonly string[] NewVersionList = ["26.12.0901", "26.12.3199", "27.1.0101", "27.1.0199"];

    public static TheoryData<string> NewVersions => new(NewVersionList);

    [Theory]
    [MemberData(nameof(InstalledVersions))]
    public void Installed_updater_sees_every_new_tag_as_newer(string installed)
    {
        foreach (var version in NewVersionList)
        {
            Assert.True(Legacy241.IsNewer("v" + version, installed), $"v{version} > {installed}");
            Assert.True(Legacy241.TryParse(version, out var parsed));
            Assert.Equal(string.Join(".", version.Split('.').Select(int.Parse)), parsed.ToString(3));
        }
    }

    [Fact]
    public void New_tags_keep_date_order_in_installed_and_current_updater()
    {
        string[] ordered = ["v26.12.0901", "v26.12.0902", "v26.12.1001", "v26.12.3199", "v27.1.0101", "v27.1.0201", "v27.10.0101"];
        for (var i = 1; i < ordered.Length; i++)
        {
            Assert.True(Legacy241.IsNewer(ordered[i], ordered[i - 1].TrimStart('v')), $"{ordered[i]} > {ordered[i - 1]}");
            Assert.False(Legacy241.IsNewer(ordered[i - 1], ordered[i].TrimStart('v')));
            Assert.True(UpdateService.IsNewer(ordered[i], ordered[i - 1].TrimStart('v')));
            Assert.False(UpdateService.IsNewer(ordered[i - 1], ordered[i].TrimStart('v')));
        }
    }

    [Theory]
    [MemberData(nameof(NewVersions))]
    public void Installed_updater_picks_the_legacy_named_files_of_a_new_release(string version)
    {
        using var release = Release(version);
        var (installer, checksums) = Legacy241.FindFiles(release.RootElement, "win");
        Assert.Equal($"tsudev-files-{version}-win-Setup.exe", installer?.Name);
        Assert.Equal($"tsudev-files-{version}-SHA256SUMS.txt", checksums?.Name);
    }

    [Theory]
    [MemberData(nameof(NewVersions))]
    public void Installed_updater_accepts_the_version_in_the_legacy_installer_name(string version)
    {
        var name = $"tsudev-files-{version}-win-Setup.exe";
        foreach (var regex in new[] { Legacy241.VersionInName(), Legacy240NameRegex() })
        {
            var match = regex.Match(name);
            Assert.True(match.Success, regex.ToString());
            Assert.Equal(version, match.Groups[1].Value);
            Assert.True(Legacy241.IsNewer(match.Groups[1].Value, "2.4.1"));
        }
        // Tên khuôn mới không khớp bản 2.4.x: chỉ bộ tên cũ dùng được cho chúng.
        Assert.DoesNotMatch(Legacy240NameRegex(), $"tsufiles_{version}_windows-x64-setup.exe");
    }

    [Fact]
    public void Installed_updater_lists_the_new_release_notes()
    {
        // ReleaseNotes.Between của 2.4.x lọc bằng IsNewer/TryParse ở trên rồi so <= bản mới nhất.
        Assert.True(Legacy241.TryParse("v26.12.0901", out var latest));
        Assert.True(Legacy241.IsNewer("v26.12.0901", "2.4.1") && Legacy241.TryParse("v26.12.0901", out var tag) && tag <= latest);
        Assert.False(Legacy241.IsNewer("v2.4.1-vn.1", "2.4.1"));
    }

    [Theory]
    [MemberData(nameof(NewVersions))]
    public void Current_updater_prefers_the_new_names(string version)
    {
        using var release = Release(version);
        var (installer, checksums) = UpdateService.FindFiles(release.RootElement, "win");
        Assert.Equal(ReleaseNames.Setup(version), installer?.Name);
        Assert.Equal(ReleaseNames.Checksums, checksums?.Name);
    }

    [Fact]
    public void Current_updater_still_reads_a_release_with_only_legacy_names()
    {
        using var release = Json(Assets("tsudev-files-2.4.1-vn.1-win-Setup.exe", "tsudev-files-2.4.1-vn.1-SHA256SUMS.txt",
            "tsudev-files-2.4.1-vn.1-linux-x64-SHA256SUMS.txt"));
        var (installer, checksums) = UpdateService.FindFiles(release.RootElement, "win");
        Assert.Equal("tsudev-files-2.4.1-vn.1-win-Setup.exe", installer?.Name);
        Assert.Equal("tsudev-files-2.4.1-vn.1-SHA256SUMS.txt", checksums?.Name);
    }

    [Theory]
    [InlineData("v26.12.0901", "26.12.0901")]
    [InlineData("v27.1.0101", "27.1.0101")]
    [InlineData("v26.12.1001-beta.1", "26.12.1001")]
    [InlineData("v2.4.1-vn.1", "2.4.1")]
    [InlineData("v1.2", "1.2.0")]
    public void Shown_version_keeps_the_characters_of_the_tag(string tag, string shown)
    {
        Assert.Equal(shown, UpdateService.Normalize(tag));
    }

    [Fact]
    public void Release_notes_keep_the_leading_zero()
    {
        var notes = ReleaseNotes.Between([("v26.12.0902", null), ("v26.12.0901", null), ("v2.4.1-vn.1", null)], "2.4.1", "26.12.0902");
        Assert.Equal(["26.12.0902", "26.12.0901"], notes.Select(n => n.Version));
    }

    [Fact]
    public void Release_files_are_named_by_the_shared_rule()
    {
        Assert.Equal("tsufiles_26.12.0901_windows-x64-setup.exe", ReleaseNames.Setup("26.12.0901"));
        Assert.Equal("tsufiles_26.12.0901_windows-x64-portable.zip", ReleaseNames.Portable("26.12.0901"));
        Assert.Equal("SHA256SUMS.txt", ReleaseNames.Checksums);
        Assert.Equal("tsudev-files-26.12.0901-win-Setup.exe", ReleaseNames.LegacySetup("26.12.0901"));
        Assert.Equal("tsudev-files-26.12.0901-win-Portable.zip", ReleaseNames.LegacyPortable("26.12.0901"));
        Assert.Equal("tsudev-files-26.12.0901-SHA256SUMS.txt", ReleaseNames.LegacyChecksums("26.12.0901"));
    }

    /// <summary>The assets a release in the new format carries (release.yml + build/build-installer.ps1), in GitHub's (alphabetical) order.</summary>
    private static JsonDocument Release(string version) => Json(Assets(
        ReleaseNames.Checksums, ReleaseNames.Checksums + ".sig",
        $"tsudev-files-{version}-provenance.intoto.jsonl",
        ReleaseNames.LegacyChecksums(version), ReleaseNames.LegacyChecksums(version) + ".sig",
        $"tsudev-files-{version}-sbom.cdx.json", $"tsudev-files-{version}-sbom.intoto.jsonl",
        ReleaseNames.LegacyPortable(version), ReleaseNames.LegacySetup(version),
        ReleaseNames.Portable(version), ReleaseNames.Setup(version)));

    private static string Assets(params string[] names) =>
        "{\"tag_name\":\"v0\",\"assets\":[" + string.Join(',', names.Select(name =>
            $"{{\"name\":\"{name}\",\"browser_download_url\":\"https://github.com/tsumind-org/tsufiles/releases/download/v0/{name}\",\"size\":1}}")) + "]}";

    private static JsonDocument Json(string text) => JsonDocument.Parse(text);

    // v2.4.0-vn.1, src/Filee.App/Services/UpdateService.cs dòng 578.
    [GeneratedRegex(@"^(?:Filee|tsudev-files)-(\d+\.\d+\.\d+)-")]
    private static partial Regex Legacy240NameRegex();

    /// <summary>Bản chép nguyên văn từ thẻ v2.4.1-vn.1 (xem đầu tệp).</summary>
    private static partial class Legacy241
    {
        internal sealed record ReleaseFile(string Name, string Url, long Size);

        [GeneratedRegex(@"^(?:Filee|tsudev-files|tsufiles)-(\d+\.\d+\.\d+)-")]
        internal static partial Regex VersionInName();

        /// <summary>Picks the installer/archive and checksum file matching the target platform from a GitHub release (null when missing).</summary>
        internal static (ReleaseFile? Installer, ReleaseFile? Checksums) FindFiles(JsonElement release, string? target = "win")
        {
            target ??= "win";
            ReleaseFile? installer = null, checksums = null;
            if (!release.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array)
                return (null, null);

            var isLinux = target.StartsWith("linux-", StringComparison.OrdinalIgnoreCase);
            var expectedInstallerSuffix = isLinux ? $"-{target}.tar.gz" : "-win-Setup.exe";
            var expectedChecksumsSuffix = isLinux ? $"-{target}-SHA256SUMS.txt" : "-SHA256SUMS.txt";

            foreach (var asset in assets.EnumerateArray())
            {
                var name = asset.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
                var url = asset.TryGetProperty("browser_download_url", out var u) ? u.GetString() ?? "" : "";
                var size = asset.TryGetProperty("size", out var s) && s.TryGetInt64(out var bytes) ? bytes : 0;
                if (name.Length == 0 || !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (name.EndsWith(expectedInstallerSuffix, StringComparison.OrdinalIgnoreCase))
                {
                    installer = new ReleaseFile(name, url, size);
                }
                else if (name.EndsWith(expectedChecksumsSuffix, StringComparison.OrdinalIgnoreCase))
                {
                    // When targeting Windows, exclude platform-specific checksum files (e.g. -linux-x64-SHA256SUMS.txt, -osx-...)
                    if (!isLinux && (name.Contains("-linux-", StringComparison.OrdinalIgnoreCase) || name.Contains("-osx-", StringComparison.OrdinalIgnoreCase)))
                        continue;

                    checksums = new ReleaseFile(name, url, size);
                }
            }
            return (installer, checksums);
        }

        /// <summary>True when release tag <paramref name="tag"/> ("v1.2.0") is a higher version than <paramref name="current"/>.</summary>
        internal static bool IsNewer(string? tag, string current) =>
            TryParse(tag, out var latest) && TryParse(current, out var installed) && latest > installed;

        /// <summary>"v1.2" / "1.2.0-beta+abc" → 1.2.0 (missing parts are 0, suffixes ignored).</summary>
        internal static bool TryParse(string? text, out Version version)
        {
            version = new Version(0, 0, 0);
            if (string.IsNullOrWhiteSpace(text))
                return false;
            var core = text.Trim().TrimStart('v', 'V').Split('-', '+')[0];
            if (!Version.TryParse(core.Contains('.') ? core : core + ".0", out var parsed))
                return false;
            version = new Version(parsed.Major, parsed.Minor, Math.Max(0, parsed.Build));
            return true;
        }
    }
}
