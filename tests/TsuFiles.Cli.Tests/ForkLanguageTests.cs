// TsuFiles: kiểm thử ngôn ngữ dòng lệnh của bản fork. Sản phẩm luôn tiếng Việt (ADR-0021); các test gốc của upstream kiểm
// câu tiếng Anh, nên module initializer đặt CliLanguage.Current = "en" cho cả assembly test; các test dưới đây tự chuyển
// sang tiếng Việt khi cần.

using System.Runtime.CompilerServices;

namespace TsuFiles.Cli.Tests;

internal static class CliTestLanguage
{
    [ModuleInitializer]
    internal static void UseEnglishForUpstreamTests() => CliLanguage.Current = "en";
}

public sealed class ForkLanguageTests
{
    [Fact]
    public void The_command_line_speaks_vietnamese_whatever_the_system_is_in()
    {
        // ADR-0021 (phiếu HD-0018): không dò ngôn ngữ hệ thống, TSUFILES_LANG không còn tác dụng.
        // CliLanguage.Current khởi tạo bằng ForkDefaults.DefaultLanguage (module initializer của test đổi nó sang "en").
        Assert.Equal("vi", Core.ForkDefaults.DefaultLanguage);
        Assert.Equal("vi", new CliTexts(Core.ForkDefaults.DefaultLanguage).Language);
        Assert.Contains("Cách dùng", Help.Text(null, Core.ForkDefaults.DefaultLanguage));
    }

    [Theory]
    [InlineData("vi")]
    [InlineData("en")]
    public void Help_names_only_tsufiles(string language)
    {
        var text = Help.Text(null, language);
        Assert.StartsWith("TsuFiles (", text.TrimStart());
        Assert.DoesNotContain("KnifeLemon", text); // chủ dự án 16/11/2026: tên cũ chỉ còn ở thông báo bản quyền (THIRD-PARTY-NOTICES.md)
        Assert.Contains("tsufiles ", text); // ADR-0003: lệnh đổi thành tsufiles, không bí danh filee
        Assert.DoesNotContain("filee ", text);
        Assert.DoesNotMatch(@"(?<![\\/.])\bFilee\b(?![./\\])", text);
    }

    [Fact]
    public void Vietnamese_texts_fall_back_to_english()
    {
        var vi = new CliTexts("vi");
        var en = new CliTexts("en");
        Assert.Equal("vi", vi.Language);
        Assert.NotEqual(en["error.no_route"], vi["error.no_route"]);
        Assert.Equal("no.such.key", vi["no.such.key"]);
    }

    [Fact]
    public void Help_is_vietnamese_or_english()
    {
        Assert.Contains("Cách dùng", Help.Text(null, "vi"));
        Assert.Contains("Cách dùng", Help.Text("convert", "vi"));
        Assert.Contains("Cách dùng", Help.Text("watch", "vi"));
        Assert.DoesNotContain("TSUFILES_LANG", Help.Text(null, "vi"));
        Assert.Contains("Usage", Help.Text(null, "en"));
    }
}
