// Files a few bytes long that ask for gigabytes or hours: repeated spaces in a spreadsheet cell, table spans over
// billions of cells, a run of a hundred thousand spaces, copies of packages that unpack without end, and pictures that are not pictures. Each must
// give a bounded result or a reasoned refusal, quickly. Every input is built here.

using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Text;
using ImageMagick;
using TsuFiles.Core.Conversion;
using TsuFiles.Engines.Archives;
using TsuFiles.Engines.Hwp.Hwpx;
using TsuFiles.Engines.Hwp.Hwpx.Docx;
using TsuFiles.Engines.Infrastructure;
using TsuFiles.Engines.Magick;
using TsuFiles.Engines.Office.Sheets;

namespace TsuFiles.Engines.Tests;

public class ConversionBudgetTests(EngineFixture fx) : IClassFixture<EngineFixture>
{
    private const string TooLarge = "error.document_too_large";

    // ───────────────────────── Spreadsheet references ─────────────────────────

    // TsuFiles (SEC-UP): references past Excel's sheet are not read.
    [Theory]
    [InlineData("XFD1048576", true)]
    [InlineData("XFE1", false)]
    [InlineData("A1048577", false)]
    [InlineData("ZZZZZZZZZZZZ1", false)]
    public void References_past_the_sheet_are_not_cells(string reference, bool accepted) =>
        Assert.Equal(accepted, CellRange.TryParseCell(reference, out _, out _));

    // ───────────────────────── Tables ─────────────────────────

    private static HCell Cell(string text, int rowSpan = 1, int colSpan = 1, int column = -1)
    {
        var cell = new HCell { RowSpan = rowSpan, ColSpan = colSpan, Column = column };
        var paragraph = new HParagraph();
        paragraph.Inlines.Add(new HText(text, default));
        cell.Blocks.Add(paragraph);
        return cell;
    }

    private static HDocument WithTable(HTable table)
    {
        var section = new HSection();
        section.Blocks.Add(table);
        var document = new HDocument();
        document.Sections.Add(section);
        return document;
    }

    [Fact]
    public void Spans_past_the_table_are_cut_to_it()
    {
        var table = new HTable();
        var row = new HRow();
        row.Cells.Add(Cell("wide", rowSpan: 100_000, colSpan: int.MaxValue));
        table.Rows.Add(row);

        var (placed, columns) = HwpxWriter.PlaceCells(table);

        Assert.Equal(1, row.Cells[0].RowSpan);
        Assert.Equal(HwpxWriter.MaxTableColumns, row.Cells[0].ColSpan);
        Assert.Equal(HwpxWriter.MaxTableColumns, columns);
        Assert.Equal(0, Assert.Single(placed[0]).Column);
    }

    [Fact]
    public void A_cell_past_the_widest_table_is_refused()
    {
        var table = new HTable();
        var row = new HRow();
        row.Cells.Add(Cell("far", column: 2_000_000_000));
        table.Rows.Add(row);

        Assert.Equal(TooLarge, Assert.Throws<ConversionRefusedException>(() => HwpxWriter.PlaceCells(table)).ErrorKey);
    }

    [Fact]
    public void A_table_of_spans_over_billions_of_cells_is_refused_by_the_writers()
    {
        var table = new HTable();
        for (var r = 0; r < 1000; r++)
        {
            var row = new HRow();
            row.Cells.Add(Cell("x", rowSpan: 100_000, colSpan: 16_384));
            table.Rows.Add(row);
        }
        var document = WithTable(table);
        var folder = fx.NewFolder();

        Assert.Equal(TooLarge, Assert.Throws<ConversionRefusedException>(() => HwpxWriter.Write(document, Path.Combine(folder, "a.hwpx"))).ErrorKey);
        Assert.Equal(TooLarge, Assert.Throws<ConversionRefusedException>(() => DocxWriter.Write(document, Path.Combine(folder, "a.docx"))).ErrorKey);
    }

    [Fact]
    public void Ordinary_spans_place_as_before()
    {
        var table = new HTable();
        var first = new HRow();
        first.Cells.Add(Cell("a", rowSpan: 2));
        first.Cells.Add(Cell("b", colSpan: 2));
        var second = new HRow();
        second.Cells.Add(Cell("c"));
        second.Cells.Add(Cell("d"));
        table.Rows.Add(first);
        table.Rows.Add(second);

        var (placed, columns) = HwpxWriter.PlaceCells(table);

        Assert.Equal(3, columns);
        Assert.Equal(new[] { 0, 1 }, placed[0].Select(p => p.Column));
        Assert.Equal(new[] { 1, 2 }, placed[1].Select(p => p.Column));
    }

    // ───────────────────────── Copies of packages ─────────────────────────

    private string Zip(params (string Name, int Bytes)[] entries)
    {
        var path = Path.Combine(fx.NewFolder(), "a.zip");
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var (name, bytes) in entries)
        {
            using var stream = zip.CreateEntry(name).Open();
            stream.Write(new byte[bytes]);
        }
        return path;
    }

    [Fact]
    public void Package_copies_are_counted_against_the_unpack_limit()
    {
        using var zip = ZipFile.OpenRead(Zip(("a", 60_000), ("b", 60_000)));
        var limit = new UnpackLimit(100_000);

        limit.Copy(zip.Entries[0], Stream.Null);
        Assert.Equal(TooLarge, Assert.Throws<ConversionRefusedException>(() => limit.Copy(zip.Entries[1], Stream.Null)).ErrorKey);
    }

    [Fact]
    public void A_part_read_whole_has_its_own_limit()
    {
        using var zip = ZipFile.OpenRead(Zip(("chapter.xhtml", 500_000)));
        var limit = new UnpackLimit(10_000_000);

        Assert.Equal(500_000, limit.Read(zip.Entries[0], 500_000).Length);
        Assert.Equal(TooLarge, Assert.Throws<ConversionRefusedException>(() => limit.Read(zip.Entries[0], 499_999)).ErrorKey);
    }

    // ───────────────────────── ImageMagick ─────────────────────────

    [Fact]
    public void Every_format_imagemagick_converts_for_tsufiles_is_allowed()
    {
        var formats = ImageEncoder.Readable.Concat(ImageEncoder.Writable)
            .Where(f => f is not ("fits" or "ani")) // read by TsuFiles itself
            .Distinct();
        foreach (var format in formats)
        {
            var magick = format switch
            {
                "raw" => MagickFormat.Dng,
                "xcf" => MagickFormat.Xcf,
                _ => ImageEncoder.ToMagickFormat(format),
            };
            var info = MagickFormatInfo.Create(magick);
            Assert.True(info is not null, $"{format}: ImageMagick has no format {magick}");
            var module = info.ModuleFormat.ToString().ToUpperInvariant();
            Assert.True(MagickSecurity.Modules.Contains(module), $"{format}: module {module} is not allowed");
        }
    }

    [Fact]
    public void Only_the_user_can_write_in_the_folder_with_the_imagemagick_policy()
    {
        var folder = MagickSecurity.Folder(ImageMagick.Configuration.ConfigurationFiles.Default);

        Assert.True(File.Exists(Path.Combine(folder, "policy.xml")));
        if (OperatingSystem.IsWindows())
            return; // %TEMP% is the user's own
        var root = Path.GetDirectoryName(folder)!;
        Assert.Equal(TsuFiles.Core.Platform.WorkFolders.Root, root);
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(root));
    }

    [Fact]
    public void Imagemagick_refuses_what_tsufiles_does_not_convert()
    {
        var postScript = "%!PS-Adobe-3.0\n%%BoundingBox: 0 0 10 10\nshowpage\n"u8.ToArray();
        var svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"10\" height=\"10\"><rect width=\"10\" height=\"10\" fill=\"red\"/></svg>"u8.ToArray();

        Assert.Throws<MagickPolicyErrorException>(() => new MagickImage(postScript));
        Assert.Throws<MagickPolicyErrorException>(() => new MagickImage("hello"u8.ToArray(), MagickFormat.Txt));
        Assert.Throws<MagickPolicyErrorException>(() => new MagickImage(svg, MagickFormat.Msvg));
        Assert.NotEmpty(MagickNET.SupportedFormats); // Magick.NET looks up formats of its own when it lists them
        using (var red = new MagickImage(MagickColors.Red, 2, 2))
        {
            var pdf = red.ToByteArray(MagickFormat.Pdf); // written: PDF is only read through Ghostscript
            Assert.Throws<MagickPolicyErrorException>(() => new MagickImage(pdf));
        }
        Assert.ThrowsAny<MagickException>(() => new MagickImage(MagickColors.Red, MagickSecurity.MaxSide + 1, 1));
    }
}

/// <summary>ImageMagick reads its policy once: it is set before any test of this assembly can start ImageMagick.</summary>
internal static class MagickPolicyFirst
{
    [ModuleInitializer]
    [SuppressMessage("Usage", "CA2255", Justification = "Tests that use ImageMagick directly may run before any engine code.")]
    internal static void Initialize() => MagickSecurity.Initialize();
}
