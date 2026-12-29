// The encoding of text files without a byte order mark (Hwp/Hwpx/TextEncoding).

using System.Text;
using TsuFiles.Engines.Hwp.Hwpx;

namespace TsuFiles.Engines.Tests;

public class TextEncodingTests
{
    static TextEncodingTests() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    private static Encoding Cp949 => Encoding.GetEncoding(949);
    private static Encoding Gbk => Encoding.GetEncoding(936);

    [Fact]
    public void Korean_cp949_text_is_recognised_and_other_code_pages_are_not_taken_for_it()
    {
        const string korean = "안녕하세요. 오늘 날씨가 좋네요! 똠방각하";
        Assert.True(TextEncoding.LooksKorean(Cp949.GetBytes(korean)));
        Assert.Equal(korean, TextEncoding.Decode(Cp949.GetBytes(korean), ansiCodePage: 1252));
        Assert.Equal(korean, TextEncoding.Decode(Cp949.GetBytes(korean), ansiCodePage: 936)); // also on Chinese Windows

        const string chinese = "我是一个学生，这是我的字幕文件。你好吗？";
        Assert.False(TextEncoding.LooksKorean(Gbk.GetBytes(chinese)));
        Assert.Equal(chinese, TextEncoding.Decode(Gbk.GetBytes(chinese), ansiCodePage: 936));

        const string french = "Café, déjà vu à l'été";
        var latin1 = Encoding.GetEncoding(1252).GetBytes(french);
        Assert.False(TextEncoding.LooksKorean(latin1));
        Assert.Equal(french, TextEncoding.Decode(latin1, ansiCodePage: 1252));
        Assert.Equal(french, TextEncoding.Decode(latin1, ansiCodePage: 949)); // Korean Windows: still Western

        // Byte order marks and UTF-16.
        Assert.Equal("가나", TextEncoding.Decode([0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes("가나")], ansiCodePage: 1252));
        Assert.Equal("가나", TextEncoding.Decode([.. Encoding.Unicode.GetPreamble(), .. Encoding.Unicode.GetBytes("가나")], ansiCodePage: 1252));
        Assert.Equal("Hi there", TextEncoding.Decode(Encoding.Unicode.GetBytes("Hi there"), ansiCodePage: 1252));
    }
}
