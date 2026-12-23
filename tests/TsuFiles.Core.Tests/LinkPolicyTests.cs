// Bảng ca danh sách trắng của mẫu UNG_HO_VA_MO_NGOAI_APP.md mục 3 điểm 9 (d), cùng các ca riêng của TsuFiles (ADR-0011:
// trang phông chữ cố định; không có trên cửa hàng có scheme riêng nên scheme cửa hàng trượt).

using TsuFiles.Core;
using TsuFiles.Core.Links;

namespace TsuFiles.Core.Tests;

public class LinkPolicyTests
{
    [Theory]
    [InlineData("https://tsumind.com/ung-ho?app=x", "https://tsumind.com/ung-ho?app=x")]
    [InlineData("HTTPS://TSUMIND.COM/", "https://tsumind.com/")]
    [InlineData("https://files.tsumind.com/", "https://files.tsumind.com/")]
    [InlineData("https://tsumind.com:443/", "https://tsumind.com/")]
    [InlineData("https://tsumind.com/a%20b", "https://tsumind.com/a%20b")]
    [InlineData("https://files.tsumind.com/feedback/#dinh-dang", "https://files.tsumind.com/feedback/#dinh-dang")]
    [InlineData("https://tsumind.com/privacy#dang-nhap", "https://tsumind.com/privacy#dang-nhap")]
    [InlineData("https://learn.microsoft.com/en-us/typography/font-list/arial", "https://learn.microsoft.com/en-us/typography/font-list/arial")]
    [InlineData("https://fonts.google.com/", "https://fonts.google.com/")]
    [InlineData("https://support.apple.com/en-us/108939", "https://support.apple.com/en-us/108939")]
    [InlineData("https://github.com/pravins/lohit", "https://github.com/pravins/lohit")]
    public void Allowed_links_open_as_the_reserialised_string(string raw, string opened)
    {
        Assert.True(LinkPolicy.TryAllow(raw, out var uri));
        Assert.Equal(opened, uri.AbsoluteUri);
    }

    [Theory]
    [InlineData("http://tsumind.com/")]
    [InlineData("https://tsumind.com.evil.vn/")]
    [InlineData("https://eviltsumind.com/")]
    [InlineData("https://user@tsumind.com/")]
    [InlineData("https://@tsumind.com/")]
    [InlineData("https://:@tsumind.com/")]
    [InlineData("https://tsumind.com:8443/")]
    [InlineData("https://tsumind.com./")]
    [InlineData("https://tsumind.com\\@evil.vn/")]
    [InlineData("https://%74sumind.com/")]
    [InlineData("https://github.com/khac/tsufiles")]
    // HD-0220 (PRODUCT_POLICY 3.10, ADR-0036): repo/Org GitHub của hệ không còn trong danh sách trắng.
    [InlineData("https://github.com/tsumind-org/tsufiles")]
    [InlineData("https://github.com/tsumind-org/tsufiles/issues/new/choose")]
    [InlineData("https://github.com/tsumind-org/tsufiles/releases/latest")]
    [InlineData("https://github.com/tsumind-orgx/a")]
    [InlineData("https://github.com/tsumind-org")]
    [InlineData("https://github.com/tsumind-org/../khac/x")]
    [InlineData("https://github.com/tsumind-org/%2e%2e/khac/x")]
    [InlineData("https://github.com/tsumind-org%2fkhac/x")]
    [InlineData("https://github.com.evil.vn/tsumind-org/")]
    [InlineData("https://xn--tsumnd-x.com/")]
    [InlineData("https://files.xn--tsumnd-x.tsumind.com/")]
    [InlineData("https://tsumínd.com/")]
    [InlineData("javascript:alert(1)")]
    [InlineData("intent://tsumind.com/#Intent;scheme=https;end")]
    [InlineData("file:///C:/Windows/System32/calc.exe")]
    [InlineData("data:text/html,x")]
    [InlineData("market://details?id=com.tsumind.files")]
    [InlineData("ms-windows-store://pdp/?productid=9NBLGGH4NNS1")]
    [InlineData("mailto:a@tsumind.com")]
    [InlineData("https://tsumind.com/a b")]
    [InlineData("https://tsumind.com/\nX")]
    [InlineData(" https://tsumind.com/")]
    [InlineData("https://127.0.0.1/")]
    [InlineData("https://[::1]/")]
    [InlineData("https://learn.microsoft.com/en-us/khac")]
    [InlineData("https://fonts.google.com/specimen/Roboto")]
    [InlineData("https://github.com/pravins/lohitx")]
    [InlineData("https://")]
    [InlineData("")]
    [InlineData(null)]
    public void Everything_else_is_refused(string? raw)
    {
        Assert.False(LinkPolicy.TryAllow(raw, out var uri));
        Assert.Null(uri);
    }

    [Fact]
    public void The_support_page_and_every_fixed_link_of_the_app_pass()
    {
        foreach (var url in new[]
        {
            ForkDefaults.SupportPageUrl, ForkDefaults.HomepageUrl, ForkDefaults.ProductPageUrl, ForkDefaults.DownloadPageUrl,
            ForkDefaults.FeedbackPageUrl,
        })
            Assert.True(LinkPolicy.TryAllow(url, out _), url);
        // Lớp máy (trình cập nhật) thôi, không mở được cho người dùng (HD-0220).
        Assert.False(LinkPolicy.TryAllow(ForkDefaults.RepositoryUrl, out _));
        Assert.Equal("https://tsumind.com/ung-ho?app=tsufiles", ForkDefaults.SupportPageUrl);
    }

    [Theory]
    [InlineData("https://user:pass@evil.vn/a/b?q=bi-mat", "https://evil.vn")]
    [InlineData("javascript:alert(1)", "javascript://")]
    [InlineData("", "(rỗng)")]
    public void Log_lines_keep_only_scheme_and_host(string raw, string label)
    {
        Assert.Equal(label, LinkPolicy.LogLabel(raw));
    }

    [Fact]
    public void Log_lines_are_cut_to_100_characters()
    {
        Assert.Equal(100, LinkPolicy.LogLabel("https://" + new string('a', 300) + ".vn/").Length);
    }
}
