// General punctuation in the copy rhwp renders: drawn with the Latin font as Word does, "…" at its real width.

using System.Text;
using System.Xml.Linq;
using TsuFiles.Engines.Hwp;
using TsuFiles.Engines.Hwp.Hwpx;
using static TsuFiles.Engines.Tests.HwpxAssert;

namespace TsuFiles.Engines.Tests;

public class RhwpLatinPunctuationTests(EngineFixture fx) : IClassFixture<EngineFixture>
{
    private static InstalledFont? Computer(string face) => new(true, _ => true, c => c == '…' ? 1.0 : 0.5);

    /// <summary>A text document whose LATIN slot is <paramref name="latin"/> and whose other slots are Calibri.</summary>
    private (XDocument Header, XDocument Section) Document(string text, string latin)
    {
        var hwpx = Path.Combine(fx.NewFolder(), "out.hwpx");
        HwpxWriter.Write(DocumentReaders.TextDocument(Encoding.UTF8.GetBytes(text)), hwpx);
        var header = Xml(hwpx, "Contents/header.xml").Document!;
        foreach (var fontface in header.Descendants(Hh + "fontface"))
            foreach (var font in fontface.Elements(Hh + "font"))
                font.SetAttributeValue("face", (string?)fontface.Attribute("lang") == "LATIN" ? latin : "Calibri");
        return (header, Xml(hwpx).Document!);
    }

    private static (string HangulFace, int Spacing) Drawn(XDocument header, XDocument section, char c)
    {
        var run = section.Descendants(Hp + "run").First(r => r.Elements(Hp + "t").Any(t => t.Value.Contains(c)));
        var shape = header.Descendants(Hh + "charPr").Single(e => (string?)e.Attribute("id") == (string?)run.Attribute("charPrIDRef"));
        var id = (string?)shape.Element(Hh + "fontRef")!.Attribute("hangul");
        var face = header.Descendants(Hh + "fontface").Single(e => (string?)e.Attribute("lang") == "HANGUL")
            .Elements(Hh + "font").Single(f => (string?)f.Attribute("id") == id);
        return ((string)face.Attribute("face")!, (int?)shape.Element(Hh + "spacing")?.Attribute("hangul") ?? 0);
    }

    [Fact]
    public void Punctuation_is_drawn_with_the_Latin_font_and_the_ellipsis_at_its_real_width()
    {
        var (header, section) = Document("Phòng …… “tên”", "Times New Roman");

        Assert.True(RhwpInput.UseLatinPunctuation(header, [section], Computer));

        Assert.Equal(("Times New Roman", 100), Drawn(header, section, '…'));
        Assert.Equal(("Times New Roman", 0), Drawn(header, section, '“'));
        Assert.Equal(("Calibri", 0), Drawn(header, section, 'P'));
        Assert.Equal("Phòng …… “tên”", string.Concat(section.Descendants(Hp + "t").Select(t => t.Value)));
    }

    [Fact]
    public void A_font_rhwp_measures_right_gets_no_spacing()
    {
        var (header, section) = Document("Phòng ……", "Segoe UI");

        Assert.True(RhwpInput.UseLatinPunctuation(header, [section], Computer));

        Assert.Equal(("Segoe UI", 0), Drawn(header, section, '…'));
    }

    [Theory]
    [InlineData("中文……")]
    [InlineData("한글……")]
    public void East_Asian_text_keeps_its_own_punctuation_font(string text)
    {
        var (header, section) = Document(text, "Times New Roman");

        Assert.False(RhwpInput.UseLatinPunctuation(header, [section], Computer));
    }
}
