// Vietnamese official letters through rhwp (TG5): the two-column heading table at the very top, the national motto in a
// font named "Times New Roman Bold". Measured on real letters against Word: the first page came out about 0.5 inch
// lower than Word's and the motto narrow and regular.

using System.Xml.Linq;
using TsuFiles.Engines.Hwp;
using static TsuFiles.Engines.Tests.DocxBuilder;
using static TsuFiles.Engines.Tests.HwpxAssert;

namespace TsuFiles.Engines.Tests;

public class DocxLetterLayoutTests(EngineFixture fx) : IClassFixture<EngineFixture>
{
    private static string Heading() =>
        "<w:tbl><w:tblPr><w:tblW w:w=\"9436\" w:type=\"dxa\"/></w:tblPr><w:tblGrid><w:gridCol w:w=\"4050\"/><w:gridCol w:w=\"5386\"/></w:tblGrid>" +
        $"<w:tr><w:tc><w:tcPr><w:tcW w:w=\"4050\" w:type=\"dxa\"/></w:tcPr>{P(R("ỦY BAN NHÂN DÂN"))}</w:tc>" +
        $"<w:tc><w:tcPr><w:tcW w:w=\"5386\" w:type=\"dxa\"/></w:tcPr>{P(R("CỘNG HÒA XÃ HỘI CHỦ NGHĨA VIỆT NAM", "<w:rFonts w:ascii=\"Times New Roman Bold\" w:hAnsi=\"Times New Roman Bold\"/>"))}</w:tc></w:tr>" +
        "</w:tbl>";

    private async Task<string> ConvertAsync(DocxBuilder docx)
    {
        var hwpx = await fx.WriteHwpxAsync(docx.Save(Path.Combine(fx.NewFolder(), "letter.docx")));
        ValidPackage(hwpx);
        return hwpx;
    }

    [Fact]
    public async Task A_letter_starting_with_a_table_has_no_empty_paragraph_above_it()
    {
        var docx = new DocxBuilder();
        docx.Paragraph(Heading() + P(R("Kính gửi: Sở Khoa học và Công nghệ.")));

        var section = Xml(await ConvertAsync(docx));

        // The page setup is in the paragraph that holds the table, as 한글 writes it: an empty paragraph of its own
        // took a line above the table.
        var first = section.Elements(Hp + "p").First();
        Assert.NotNull(first.Descendants(Hp + "secPr").SingleOrDefault());
        Assert.NotNull(first.Descendants(Hp + "tbl").FirstOrDefault());
        Assert.Equal(2, section.Elements(Hp + "p").Count());
    }

    [Fact]
    public async Task A_word_table_takes_no_more_room_than_its_rows()
    {
        var docx = new DocxBuilder();
        docx.Paragraph(P(R("Trên bảng")) + Heading() + P(R("Dưới bảng")));

        var section = Xml(await ConvertAsync(docx));

        // No 5 mm under the table: Word puts the next paragraph right under it.
        var table = section.Descendants(Hp + "tbl").Single();
        Assert.Equal("0", (string?)table.Element(Hp + "outMargin")!.Attribute("bottom"));
    }

    [Fact]
    public async Task A_font_named_with_its_style_is_drawn_with_the_family_in_that_style()
    {
        var docx = new DocxBuilder();
        docx.Paragraph(Heading());
        var hwpx = await ConvertAsync(docx);

        var copy = RhwpInput.Prepare(hwpx, Path.GetDirectoryName(hwpx)!, Computer);

        Assert.NotNull(copy);
        ValidPackage(copy);
        var head = Xml(copy, "Contents/header.xml");
        var faces = head.Descendants(Hh + "font").Select(f => (string)f.Attribute("face")!).ToList();
        Assert.DoesNotContain("Times New Roman Bold", faces);
        var motto = RunOf(Xml(copy), "NAM");
        var shape = HeadItem(copy, "charPr", (string)motto.Attribute("charPrIDRef")!);
        var latin = (string)shape.Element(Hh + "fontRef")!.Attribute("latin")!;
        Assert.Equal("Times New Roman", (string)head.Descendants(Hh + "fontface").Single(f => (string?)f.Attribute("lang") == "LATIN")
            .Elements(Hh + "font").Single(f => (string?)f.Attribute("id") == latin).Attribute("face")!);
        Assert.NotNull(shape.Element(Hh + "bold"));
        Assert.Null(shape.Element(Hh + "italic"));
        // In 한글's order: bold comes after the size and offset elements, before underline.
        var names = shape.Elements().Select(e => e.Name.LocalName).ToList();
        Assert.True(names.IndexOf("bold") > names.IndexOf("offset"));
        if (names.Contains("underline"))
            Assert.True(names.IndexOf("bold") < names.IndexOf("underline"));

        // The other cell's shape (plain Times New Roman) stays regular.
        var plain = HeadItem(copy, "charPr", (string)RunOf(Xml(copy), "DÂN").Attribute("charPrIDRef")!);
        Assert.Null(plain.Element(Hh + "bold"));
    }

    [Fact]
    public async Task Justified_lines_reach_the_margin()
    {
        const string Times = "<w:rFonts w:ascii=\"Times New Roman\" w:hAnsi=\"Times New Roman\"/><w:sz w:val=\"28\"/>";
        var docx = new DocxBuilder();
        docx.Paragraph(P(R("Can cu Luat", Times), "<w:jc w:val=\"both\"/>") + P(R("Noi nhan van ban", Times)) +
                       P(R("中文 和 汉字", Times), "<w:jc w:val=\"both\"/>"));
        var hwpx = await ConvertAsync(docx);

        var copy = RhwpInput.Prepare(hwpx, Path.GetDirectoryName(hwpx)!, Computer);

        Assert.NotNull(copy);
        ValidPackage(copy);
        // rhwp counts the space at the end of a line: the margin gives it back (half an em of 14 pt on this computer).
        Assert.Equal(("0", -700, -1400), Shape("Luat"));
        Assert.Equal(("0", 0, 0), Shape("nhan")); // left aligned
        Assert.Equal(("0", 0, 0), Shape("中文")); // breaks between any two characters, without a space

        (string Condense, int Right, int Doubled) Shape(string text)
        {
            var shape = HeadItem(copy, "paraPr", (string)RunOf(Xml(copy), text).Parent!.Attribute("paraPrIDRef")!);
            int Right(string branch) => (int)shape.Descendants(Hp + branch).Single().Descendants(Hc + "right").Single().Attribute("value")!;
            return ((string)shape.Attribute("condense")!, Right("case"), Right("default"));
        }
    }

    [Theory]
    [InlineData("Times New Roman Bold", "Times New Roman", true, false)]
    [InlineData("Times New Roman Bold Italic", "Times New Roman", true, true)]
    [InlineData("Arial Italic", "Arial", false, true)]
    [InlineData("Arial Regular", "Arial", false, false)]
    public void Style_words_at_the_end_of_a_font_name_become_the_style(string face, string family, bool bold, bool italic) =>
        Assert.Equal((family, bold, italic), RhwpInput.StyledFace(face, Computer));

    [Theory]
    [InlineData("Times New Roman")] // no style words ("Roman" is part of the name)
    [InlineData("Arial Black")] // a family of its own, heavier than Arial Bold
    [InlineData("Segoe UI Bold")] // installed under that very name
    [InlineData("Missing Font Bold")] // the family is not installed either: rhwp's fallback as before
    public void Other_font_names_stay(string face) => Assert.Null(RhwpInput.StyledFace(face, Computer));

    /// <summary>
    /// Times New Roman and Arial installed, plus a family really named "Segoe UI Bold"; a styled name is found as its
    /// family, as on Windows.
    /// </summary>
    private static InstalledFont? Computer(string face) => face switch
    {
        "Times New Roman" or "Times New Roman Bold" or "Times New Roman Bold Italic" => Font("Times New Roman"),
        "Arial" or "Arial Italic" or "Arial Regular" or "Arial Black" => Font(face == "Arial Black" ? "Arial Black" : "Arial"),
        "Segoe UI Bold" => Font("Segoe UI Bold"),
        _ => null,
    };

    private static InstalledFont Font(string family) => new(true, _ => true, _ => 0.5, null, family);

    private static XElement RunOf(XElement section, string text) =>
        section.Descendants(Hp + "run").First(r => r.Elements(Hp + "t").Any(t => t.Value.Contains(text, StringComparison.Ordinal)));
}
