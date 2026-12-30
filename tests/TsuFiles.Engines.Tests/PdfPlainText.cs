using System.Text;
using TsuFiles.Engines.Hwp.Hwpx;
using TsuFiles.Engines.Pdf;

namespace TsuFiles.Engines.Tests;

/// <summary>The text of a PDF as the document reader sees it: paragraphs (table cells too) separated by an empty line.</summary>
internal static class PdfPlainText
{
    public static string Of(string pdf, string mediaFolder)
    {
        var paragraphs = PdfDocumentReader.Read(pdf, mediaFolder).Sections.SelectMany(s => Paragraphs(s.Blocks))
            .Select(p => string.Concat(p.Inlines.SelectMany(i => i is HLink link ? link.Content : [i]).Select(i => i switch
            {
                HText t => t.Text,
                HTab => "\t",
                HLineBreak => "\r\n",
                _ => "",
            })).Trim())
            .Where(text => text.Length > 0);
        return string.Join("\r\n\r\n", paragraphs);
    }

    private static IEnumerable<HParagraph> Paragraphs(IEnumerable<HBlock> blocks) => blocks.SelectMany(b => b switch
    {
        HParagraph paragraph => [paragraph],
        HTable table => table.Rows.SelectMany(r => r.Cells).SelectMany(c => Paragraphs(c.Blocks)),
        _ => Enumerable.Empty<HParagraph>(),
    });
}
