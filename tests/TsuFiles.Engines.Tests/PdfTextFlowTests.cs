// PdfTextFlow on a page like a wide spreadsheet printout (short numbers in wide columns): PDFium took its lines as
// running down and gave every letter its own line; with the hint it reads the rows across, and finds no extra text.

using System.Runtime.InteropServices;
using System.Text;
using TsuFiles.Engines.Pdf;

namespace TsuFiles.Engines.Tests;

public class PdfTextFlowTests(EngineFixture fx) : IClassFixture<EngineFixture>
{
    private const int Rows = 20;
    private const int Columns = 6;

    /// <summary>
    /// A landscape A4 page with a two-digit number every 140 pt across and every 14 pt down, each digit its own text
    /// object as rhwp draws them.
    /// </summary>
    private string SparseTable()
    {
        var pdf = new PdfBuilder().NewPage(842, 595);
        var font = pdf.Font();
        for (var r = 0; r < Rows; r++)
            for (var c = 0; c < Columns; c++)
            {
                var x = 40.0 + c * 140;
                foreach (var digit in $"{(r * Columns + c) % 90 + 10}")
                {
                    pdf.Line(digit.ToString(), 10, font, x, 60 + r * 14);
                    x += pdf.Width(digit.ToString(), 10, font);
                }
            }
        return pdf.Save(Path.Combine(fx.NewFolder(), "sheet.pdf"));
    }

    [Fact]
    public void Wide_sparse_table_reads_across_with_the_hint()
    {
        var path = SparseTable();
        var before = Pdfium.Text(path);
        // The page as rhwp draws it: PDFium reads down, a line per letter.
        Assert.True(Lines(before) > Rows * Columns, $"expected the letters on lines of their own in {path}, got:\n{before}");

        PdfTextFlow.Mark(path, CancellationToken.None);

        var after = Pdfium.Text(path);
        var lines = after.Split("\r\n").Where(l => l.Trim().Length > 0).ToList();
        Assert.Equal(Rows, lines.Count);
        Assert.Equal("10 11 12 13 14 15", string.Join(' ', lines[0].Split(' ', StringSplitOptions.RemoveEmptyEntries)));
        // The hint is a space to search and copy: no other character came with it.
        Assert.Equal(Without(before), Without(after));
    }

    [Fact]
    public void Hint_is_invisible()
    {
        var path = SparseTable();
        var before = Ink(path);
        PdfTextFlow.Mark(path, CancellationToken.None);
        Assert.Equal(before, Ink(path));
    }

    [Fact]
    public void Unreadable_file_is_left_as_it_is()
    {
        var path = Path.Combine(fx.NewFolder(), "broken.pdf");
        File.WriteAllText(path, "not a PDF");
        PdfTextFlow.Mark(path, CancellationToken.None);
        Assert.Equal("not a PDF", File.ReadAllText(path));
        Assert.Single(Directory.GetFiles(Path.GetDirectoryName(path)!));
    }

    private static int Lines(string text) => text.Split("\r\n").Count(l => l.Trim().Length > 0);

    private static string Without(string text) => new([.. text.Where(c => !char.IsWhiteSpace(c))]);

#pragma warning disable CA1416
    private static int Ink(string pdf)
    {
        using var bitmap = PDFtoImage.Conversion.ToImage(File.ReadAllBytes(pdf), 0,
            options: new PDFtoImage.RenderOptions(Dpi: 50, BackgroundColor: SkiaSharp.SKColors.White));
        var count = 0;
        for (var y = 0; y < bitmap.Height; y++)
            for (var x = 0; x < bitmap.Width; x++)
                if (bitmap.GetPixel(x, y).Red < 245)
                    count++;
        return count;
    }
#pragma warning restore CA1416

    /// <summary>The text of the first page as PDFium's text page reads it (the reader Chrome and Edge share).</summary>
    private static class Pdfium
    {
        [DllImport("pdfium")] private static extern void FPDF_InitLibrary();
        [DllImport("pdfium", CharSet = CharSet.Ansi)] private static extern IntPtr FPDF_LoadDocument(string path, string? password);
        [DllImport("pdfium")] private static extern void FPDF_CloseDocument(IntPtr document);
        [DllImport("pdfium")] private static extern IntPtr FPDF_LoadPage(IntPtr document, int index);
        [DllImport("pdfium")] private static extern void FPDF_ClosePage(IntPtr page);
        [DllImport("pdfium")] private static extern IntPtr FPDFText_LoadPage(IntPtr page);
        [DllImport("pdfium")] private static extern void FPDFText_ClosePage(IntPtr text);
        [DllImport("pdfium")] private static extern int FPDFText_CountChars(IntPtr text);
        [DllImport("pdfium")] private static extern int FPDFText_GetText(IntPtr text, int start, int count, [Out] ushort[] buffer);

        private static readonly Lock Gate = new();

        public static string Text(string path)
        {
            lock (Gate)
            {
                FPDF_InitLibrary();
                var document = FPDF_LoadDocument(path, null);
                Assert.NotEqual(IntPtr.Zero, document);
                var page = FPDF_LoadPage(document, 0);
                var text = FPDFText_LoadPage(page);
                try
                {
                    var count = FPDFText_CountChars(text);
                    var buffer = new ushort[count + 1];
                    var written = FPDFText_GetText(text, 0, count, buffer);
                    var builder = new StringBuilder();
                    for (var i = 0; i < Math.Max(0, written - 1); i++)
                        builder.Append((char)buffer[i]);
                    return builder.ToString();
                }
                finally
                {
                    FPDFText_ClosePage(text);
                    FPDF_ClosePage(page);
                    FPDF_CloseDocument(document);
                }
            }
        }
    }
}
