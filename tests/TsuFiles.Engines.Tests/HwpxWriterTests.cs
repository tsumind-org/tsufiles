// The HWPX the built-in PDF renderer draws: output is checked structurally, read back from its section XML and rendered
// with rhwp, plus the writer's small helpers. DOCX has its own tests (DocxToHwpxTests).

using System.IO.Compression;
using System.Text;
using ImageMagick;
using TsuFiles.Core.Conversion;
using TsuFiles.Core.Formats;
using TsuFiles.Core.Presets;
using TsuFiles.Core.Settings;
using TsuFiles.Engines.Hwp.Hwpx;
using static TsuFiles.Engines.Tests.HwpxAssert;

namespace TsuFiles.Engines.Tests;

public class HwpxWriterTests(EngineFixture fx) : IClassFixture<EngineFixture>
{
    private async Task<string> ConvertAsync(string input, string target = "hwpx")
    {
        if (target == "hwpx")
            return await fx.WriteHwpxAsync(input);
        var job = await fx.ConvertAsync([input], new Preset { TargetFormat = target });
        var errors = string.Join("; ", job.Files.Select(f => $"{f.ErrorKey} {f.ErrorDetail}"));
        Assert.True(job.State == JobState.Completed, errors);
        return job.Outputs.Single();
    }

    [Fact]
    public async Task Spaces_are_as_wide_as_the_font_makes_them()
    {
        // 한글's default (and rhwp's) is half a character, twice Calibri's space: lines wrapped early (issue #510).
        var docx = EngineFixture.MakeDocx(fx.NewFolder(), "spaces.docx", "two words");

        var shapes = Xml(await ConvertAsync(docx), "Contents/header.xml").Descendants(Hh + "charPr").ToList();

        Assert.NotEmpty(shapes);
        Assert.All(shapes, shape => Assert.Equal("1", (string?)shape.Attribute("useFontSpace")));
    }

    [Fact]
    public async Task Tables_with_merged_cells_keep_a_consistent_grid()
    {
        // Row and column spans inside the body: every grid position must be covered exactly once.
        static string Cell(string text, string properties = "") => $"<w:tc><w:tcPr>{properties}</w:tcPr>{DocxBuilder.P(DocxBuilder.R(text))}</w:tc>";
        var docx = new DocxBuilder().Paragraph(
            "<w:tbl><w:tblPr/><w:tblGrid><w:gridCol w:w=\"2000\"/><w:gridCol w:w=\"2000\"/><w:gridCol w:w=\"2000\"/></w:tblGrid>" +
            "<w:tr>" + Cell("세로 병합", "<w:vMerge w:val=\"restart\"/>") + Cell("가로 병합", "<w:gridSpan w:val=\"2\"/>") + "</w:tr>" +
            "<w:tr>" + Cell("", "<w:vMerge/>") + Cell("B") + Cell("C") + "</w:tr>" +
            "<w:tr>" + Cell("D") + Cell("E") + Cell("F") + "</w:tr></w:tbl>").Save(Path.Combine(fx.NewFolder(), "table.docx"));

        var hwpx = await ConvertAsync(docx);

        ValidPackage(hwpx, expectImages: 0);
        var cells = Xml(hwpx).Descendants(Hp + "tc").Select(tc => (
            Row: (int)tc.Element(Hp + "cellAddr")!.Attribute("rowAddr")!, Col: (int)tc.Element(Hp + "cellAddr")!.Attribute("colAddr")!,
            RowSpan: (int)tc.Element(Hp + "cellSpan")!.Attribute("rowSpan")!, ColSpan: (int)tc.Element(Hp + "cellSpan")!.Attribute("colSpan")!,
            Height: (int)tc.Element(Hp + "cellSz")!.Attribute("height")!)).ToList();
        // Every grid position of the 3×3 table is covered exactly once.
        var covered = cells.SelectMany(c => Enumerable.Range(c.Row, c.RowSpan).SelectMany(r => Enumerable.Range(c.Col, c.ColSpan).Select(col => (r, col)))).ToList();
        Assert.Equal(9, covered.Count);
        Assert.Equal(9, covered.Distinct().Count());
        // Merged cells are as tall as the rows they span (as 한글 writes them).
        var rowHeight = (int row) => cells.First(c => c.Row == row && c.RowSpan == 1).Height;
        Assert.Equal(rowHeight(0) + rowHeight(1), cells.Single(c => c.RowSpan == 2).Height);
        RenderWithRhwp(fx, hwpx, "hwpx-merged-table");
    }

    [Fact]
    public void Hwp_and_hwpx_are_no_longer_formats_users_convert()
    {
        // Phiếu TG1 G3a-2: the HWPX writer only feeds the built-in PDF renderer.
        Assert.Null(FormatRegistry.FindById("hwpx"));
        Assert.Null(FormatRegistry.FindById("hwp"));
        Assert.DoesNotContain(fx.Converters, c => c.Edges.Any(e => e.From is "hwp" or "hwpx" || e.To is "hwp" or "hwpx"));
        var catalog = new ConverterCatalog(fx.Converters) { Priority = new AppSettings().EnginePriority };
        Assert.Equal("rhwp", Assert.Single(catalog.CreatePlanner(["rhwp"]).Plan("docx", "pdf")!.Steps).Converter.Id);
    }

    [Theory]
    [InlineData("2in", 14400)]
    [InlineData("96px", 7200)]
    [InlineData("10mm", 2834)]
    [InlineData("1cm", 2834)]
    [InlineData("12pt", 1200)]
    [InlineData("abc", null)]
    [InlineData(null, null)]
    public void Lengths_are_converted_to_hwpunit(string? value, int? expected)
    {
        var actual = HwpxUnits.ParseLength(value);
        if (expected is null)
            Assert.Null(actual);
        else
            Assert.InRange(actual!.Value, expected.Value - 2, expected.Value + 2);
    }

    [Theory]
    [InlineData(0.1, "0.1 mm")]
    [InlineData(0.13, "0.12 mm")]
    [InlineData(0.353, "0.4 mm")]
    [InlineData(1.2, "1.0 mm")]
    [InlineData(9, "5.0 mm")]
    public void Line_widths_snap_to_the_widths_hangul_offers(double mm, string expected) =>
        Assert.Equal(expected, HwpxWriter.LineWidth(mm));

    [Fact]
    public void Text_is_escaped_and_invalid_xml_characters_removed() =>
        Assert.Equal("a &lt;b&gt; &amp; c", HwpxWriter.Escape("a <b> & c\u000B\u0001"));

    [Fact]
    public void Hangul_is_measured_wider_than_latin_text() =>
        Assert.True(HwpxWriter.TextWidth("가나다", 1000) > HwpxWriter.TextWidth("abc", 1000) * 1.5);

    [Fact]
    public void A_write_that_fails_leaves_no_temporary_file()
    {
        // A picture another program holds open when the package is written: the write fails, and leaves nothing.
        var dir = fx.NewFolder();
        var picture = Path.Combine(dir, "locked.png");
        using (var image = new MagickImage(MagickColors.Red, 2, 2))
            image.Write(picture, MagickFormat.Png);
        var paragraph = new HParagraph();
        paragraph.Inlines.Add(new HImage(picture) { Width = 1000, Height = 1000 });
        var section = new HSection();
        section.Blocks.Add(paragraph);
        var document = new HDocument();
        document.Sections.Add(section);

        using (new FileStream(picture, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.ThrowsAny<IOException>(() => HwpxWriter.Write(document, Path.Combine(dir, "report.hwpx")));
        Assert.Equal([picture], Directory.GetFiles(dir));
    }
}
