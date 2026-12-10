// TsuFiles: "Gửi bằng Lotus Share" chỉ mở ứng dụng Lotus Share đã cài kèm đường dẫn tệp (không nói giao thức mạng).

using TsuFiles.Core;
using TsuFiles.Core.Share;

namespace TsuFiles.Core.Tests;

public class LotusShareTests
{
    private static string? Env(string name) => name switch
    {
        "ProgramFiles" => @"C:\Program Files",
        "LOCALAPPDATA" => @"C:\Users\a\AppData\Local",
        "HOME" => "/Users/a",
        _ => null,
    };

    [Fact]
    public void Full_host_literals_stay_on_the_ecosystem_domain()
    {
        // Viết đủ tên máy chủ cho cổng check-network-egress.sh (bộ quy ước ADR-0008) nhưng vẫn theo EcosystemDomain.
        Assert.Equal("https://files." + ForkDefaults.EcosystemDomain, ForkDefaults.ProductPageUrl);
        Assert.Equal("https://lotus." + ForkDefaults.EcosystemDomain, LotusShare.DownloadUrl);
    }

    [Fact]
    public void Windows_prefers_the_install_location_the_installer_wrote()
    {
        var list = LotusShare.Candidates("windows", Env, [@"D:\Apps\Lotus Share"]);
        Assert.Equal(Path.Combine(@"D:\Apps\Lotus Share", "lotus_share.exe"), list[0]);
        Assert.Contains(Path.Combine(@"C:\Program Files", "Lotus Share", "lotus_share.exe"), list);
        Assert.Contains(Path.Combine(@"C:\Users\a\AppData\Local", "Programs", "Lotus Share", "lotus_share.exe"), list);
    }

    [Fact]
    public void Windows_falls_back_to_the_per_user_TsuMIND_folder_before_the_old_locations()
    {
        // HD-0135: Lotus Share from CN2 installs per user under TsuMIND; older installs stay findable after it.
        var list = LotusShare.Candidates("windows", Env, []);
        Assert.Equal(
        [
            Path.Combine(@"C:\Users\a\AppData\Local", "Programs", "TsuMIND", "Lotus Share", "lotus_share.exe"),
            Path.Combine(@"C:\Program Files", "Lotus Share", "lotus_share.exe"),
            Path.Combine(@"C:\Users\a\AppData\Local", "Programs", "Lotus Share", "lotus_share.exe"),
        ], list);

        var withRegistry = LotusShare.Candidates("windows", Env, [@"D:\Apps\Lotus Share"]);
        Assert.Equal(Path.Combine(@"D:\Apps\Lotus Share", "lotus_share.exe"), withRegistry[0]);
        Assert.Equal(list, withRegistry.Skip(1));
    }

    [Fact]
    public void Windows_without_LOCALAPPDATA_keeps_only_Program_Files()
    {
        var list = LotusShare.Candidates("windows", name => name == "ProgramFiles" ? @"C:\Program Files" : null, []);
        Assert.Equal([Path.Combine(@"C:\Program Files", "Lotus Share", "lotus_share.exe")], list);
    }

    [Fact]
    public void Linux_and_macOS_look_only_where_the_official_packages_install()
    {
        Assert.Equal(["/opt/lotus-share/lotus_share", "/usr/bin/lotus-share"], LotusShare.Candidates("linux", Env, []));
        Assert.Equal(["/Applications/Lotus Share.app", "/Users/a/Applications/Lotus Share.app"], LotusShare.Candidates("macos", Env, []));
        Assert.Empty(LotusShare.Candidates("freebsd", Env, []));
    }

    [Fact]
    public void Paths_go_as_separate_absolute_arguments_never_through_a_shell()
    {
        var start = LotusShare.StartInfo("/opt/lotus-share/lotus_share", ["a b.jpg", "-t"]);
        Assert.False(start.UseShellExecute);
        Assert.Equal("/opt/lotus-share/lotus_share", start.FileName);
        Assert.Equal(2, start.ArgumentList.Count);
        // A file named like a flag ("-t" = send text) reaches Lotus Share as a full path, so it stays a file.
        Assert.All(start.ArgumentList, a => Assert.True(Path.IsPathRooted(a)));
        Assert.EndsWith("a b.jpg", start.ArgumentList[0]);
    }

    [Fact]
    public void On_macOS_the_files_are_handed_over_through_open()
    {
        var start = LotusShare.StartInfo("/Applications/Lotus Share.app", ["/tmp/x.pdf"]);
        Assert.Equal("/usr/bin/open", start.FileName);
        Assert.Equal(["-b", "com.tsumind.lotusshare", Path.GetFullPath("/tmp/x.pdf")], start.ArgumentList);
    }

    [Theory]
    [InlineData("<key>CFBundleIdentifier</key><string>com.tsumind.lotusshare</string>", "com.tsumind.lotusshare")]
    [InlineData("<key>CFBundleIdentifier</key><string>com.tsudev.lotusshare</string>", "com.tsudev.lotusshare")] // TMNC-EXCEPTION: B8
    [InlineData("bplist00\u00d1\u0001\u0002_\u0010\u0012CFBundleIdentifier_\u0010\u0015com.tsudev.lotusshare", "com.tsudev.lotusshare")] // TMNC-EXCEPTION: B8
    [InlineData("<key>CFBundleIdentifier</key><string>org.example.other</string>", "com.tsumind.lotusshare")]
    [InlineData(null, "com.tsumind.lotusshare")]
    public void On_macOS_a_Lotus_Share_not_yet_renamed_is_opened_by_its_previous_bundle_id(string? plist, string expected)
    {
        // TM7 B8: Lotus Share moves to com.tsumind.lotusshare; an installed copy that still has com.tsudev.lotusshare is // TMNC-EXCEPTION: B8
        // opened under that id, since open -b would not find it otherwise.
        var app = Path.Combine(Path.GetTempPath(), "lotus-" + Guid.NewGuid().ToString("N"), "Lotus Share.app");
        try
        {
            Directory.CreateDirectory(Path.Combine(app, "Contents"));
            if (plist is not null)
                File.WriteAllText(Path.Combine(app, "Contents", "Info.plist"), plist, System.Text.Encoding.Latin1);
            Assert.Equal(expected, LotusShare.StartInfo(app, ["/tmp/x.pdf"]).ArgumentList[1]);
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(app)!, recursive: true);
        }
    }

    [Fact]
    public void Nothing_starts_when_no_result_is_left_on_disk()
    {
        var gone = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "x.jpg");
        Assert.False(LotusShare.Send("/nonexistent/lotus_share", [gone]));
    }
}
