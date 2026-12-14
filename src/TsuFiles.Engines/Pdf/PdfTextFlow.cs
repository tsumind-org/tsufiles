// A hint for PDF readers that a page's lines run across, for the PDFs TsuFiles draws from spreadsheets.
//
// PDFium (Chrome, Edge, the PDF → DOCX reader) guesses whether a page's text runs across or down from the boxes of its
// text objects: it marks the columns and the rows of the page they cover and reads the lines down when the covered
// rows are a larger share than the covered columns (CPDF_TextPage::FindTextlineFlowOrientation). A wide table with
// short numbers in wide columns covers few columns, so search, select and copy took every letter as its own line
// (docs/PLAN.md TG5: "BaoCaoThongKe…" recall 0.087). Excel's own PDFs draw a whole row as one text object.
//
// The hint is one invisible character (text rendering mode 3) at the foot of the page, stretched across it: a
// low line of standard Helvetica, whose glyph covers its whole width, so the page's text covers every column and
// PDFium reads it across. Its ToUnicode maps it to a space, so search and copy find no stray character. Standard
// 14 fonts need no embedding, and PDF/A-2 asks none for invisible text either. The page's own content is wrapped
// in q / Q, so whatever state it leaves behind does not move the hint.

using System.Text;
using PdfSharp.Pdf;
using PdfSharp.Pdf.Advanced;

namespace TsuFiles.Engines.Pdf;

internal static class PdfTextFlow
{
    private const string FontName = "/TsuFilesFlow";

    /// <summary>Margin left on both sides (8 mm, the margin SheetDocument prints with).</summary>
    private const double Margin = 22.68;

    /// <summary>Helvetica's low line: 556 units wide, drawn from -125 to -75 below the baseline.</summary>
    private const double GlyphWidth = 0.556;

    private static readonly byte[] ToUnicode = Encoding.ASCII.GetBytes(
        "/CIDInit /ProcSet findresource begin\n12 dict begin\nbegincmap\n" +
        "/CIDSystemInfo << /Registry (Adobe) /Ordering (UCS) /Supplement 0 >> def\n" +
        "/CMapName /Adobe-Identity-UCS def\n/CMapType 2 def\n" +
        "1 begincodespacerange\n<00> <FF>\nendcodespacerange\n" +
        "1 beginbfchar\n<5F> <0020>\nendbfchar\n" +
        "endcmap\nCMapName currentdict /CMap defineresource pop\nend\nend\n");

    /// <summary>
    /// Adds the hint to every page of the PDF at <paramref name="path"/>. A PDF PDFsharp can't rewrite is left as it
    /// is: the hint only helps readers find lines, the PDF is complete without it.
    /// </summary>
    public static void Mark(string path, CancellationToken ct)
    {
        var marked = path + ".flow";
        try
        {
            using (var document = PdfSharpConverter.OpenForChanges(path, ct))
            {
                PdfDictionary? font = null;
                foreach (var page in document.Pages)
                {
                    ct.ThrowIfCancellationRequested();
                    font ??= Font(document);
                    Mark(document, page, font);
                }
                document.Save(marked);
            }
            File.Move(marked, path, overwrite: true);
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not OutOfMemoryException)
        {
            // Unreadable by PDFsharp or a page it can't extend: the PDF rhwp wrote stays as it is.
        }
        finally
        {
            File.Delete(marked);
        }
    }

    private static PdfDictionary Font(PdfDocument document)
    {
        var map = new PdfDictionary(document);
        document.Internals.AddObject(map);
        map.CreateStream(ToUnicode);

        var font = new PdfDictionary(document);
        document.Internals.AddObject(font);
        font.Elements.SetName("/Type", "/Font");
        font.Elements.SetName("/Subtype", "/Type1");
        font.Elements.SetName("/BaseFont", "/Helvetica");
        font.Elements.SetName("/Encoding", "/WinAnsiEncoding");
        font.Elements["/ToUnicode"] = map.Reference;
        return font;
    }

    private static void Mark(PdfDocument document, PdfPage page, PdfDictionary font)
    {
        var contents = PdfCompressor.Resolve(page.Elements["/Contents"]) switch
        {
            PdfDictionary { Stream: not null } single => [page.Elements["/Contents"]!],
            PdfArray parts => parts.Elements.ToList(),
            _ => null,
        };
        if (contents is null || OwnResources(document, page) is not { } resources)
            return; // an empty page or one PDFsharp reads oddly: no lines to find
        if (PdfCompressor.Resolve(resources.Elements["/Font"]) is not PdfDictionary fonts)
        {
            fonts = new PdfDictionary(document);
            resources.Elements["/Font"] = fonts;
        }
        fonts.Elements[FontName] = font.Reference;

        // The media box, not the page size PDFsharp reports for a turned page: the hint goes in the page's own space.
        var box = page.MediaBox;
        var left = box.X1 + Margin;
        var width = Math.Max(1, box.X2 - box.X1 - 2 * Margin);
        // 40 pt tall glyphs make the low line 2 pt high, 5 to 7 pt above the bottom edge: below anything a page prints.
        var hint = FormattableString.Invariant(
            $"Q\nq BT {FontName} 1 Tf 3 Tr {width / GlyphWidth:0.###} 0 0 40 {left:0.###} {box.Y1 + 10:0.###} Tm (_) Tj ET Q\n");

        var array = new PdfArray(document);
        array.Elements.Add(Stream(document, "q\n"u8.ToArray()));
        foreach (var part in contents)
            array.Elements.Add(part);
        array.Elements.Add(Stream(document, Encoding.ASCII.GetBytes(hint)));
        page.Elements["/Contents"] = array;
    }

    private static PdfReference Stream(PdfDocument document, byte[] bytes)
    {
        var stream = new PdfDictionary(document);
        document.Internals.AddObject(stream);
        stream.CreateStream(bytes);
        return stream.Reference!;
    }

    /// <summary>The page's own resources: inherited ones are copied onto the page, so other pages don't share the change.</summary>
    private static PdfDictionary? OwnResources(PdfDocument document, PdfPage page)
    {
        if (PdfCompressor.Resolve(page.Elements["/Resources"]) is PdfDictionary own)
            return own;
        PdfDictionary? node = PdfCompressor.Resolve(page.Elements["/Parent"]) as PdfDictionary;
        for (var depth = 0; node is not null && depth < 64; depth++)
        {
            if (PdfCompressor.Resolve(node.Elements["/Resources"]) is PdfDictionary inherited)
            {
                var copy = new PdfDictionary(document);
                foreach (var key in inherited.Elements.Keys)
                    copy.Elements[key] = key == "/Font" && PdfCompressor.Resolve(inherited.Elements[key]) is PdfDictionary f
                        ? f.Clone()
                        : inherited.Elements[key];
                page.Elements["/Resources"] = copy;
                return copy;
            }
            node = PdfCompressor.Resolve(node.Elements["/Parent"]) as PdfDictionary;
        }
        return null;
    }
}
