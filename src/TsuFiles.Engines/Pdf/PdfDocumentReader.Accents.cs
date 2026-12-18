// The marks of a scan's recognized words, put right across the whole document (Ocr/RecognizedAccents) before its
// pages are laid out: the words of every page are read first, the recognized ones grouped into lines, corrected, and
// the pages then built from those words. The numbers of its chapter headings are put right the same way
// (Ocr/ChapterNumbers).

using TsuFiles.Engines.Ocr;
using UglyToad.PdfPig.Content;

namespace TsuFiles.Engines.Pdf;

internal sealed partial class PdfDocumentReader
{
    /// <summary>Each page's words (by page number) read and corrected ahead of <see cref="ReadPage"/>, or null.</summary>
    private Dictionary<int, List<TextWord>>? _readWords;

    /// <summary>
    /// Reads the words of every page in <paramref name="pages"/> and, when some were recognized (an OCR layer), puts
    /// their marks right from the document's own text; <see cref="ReadPage"/> then takes them from here.
    /// </summary>
    private void ReadRecognizedWords(List<Page> pages)
    {
        _readWords = pages.ToDictionary(p => p.Number, p => PageWords(p));

        var lines = _readWords.Values.SelectMany(words => RecognizedLines(words).Select(line => (words, line))).ToList();
        if (lines.Count == 0)
            return;
        var corrected = RecognizedAccents.Correct(lines.Select(l => (IReadOnlyList<string>)l.line.Select(i => l.words[i].Text).ToList()).ToList());
        for (var n = 0; n < lines.Count; n++)
        {
            var (words, line) = lines[n];
            for (var k = 0; k < line.Count; k++)
                if (corrected[n][k] != words[line[k]].Text)
                    words[line[k]] = words[line[k]] with { Text = corrected[n][k] };
        }

        // Chapter numbers Tesseract lost or garbled ("Chương" alone, "Chương HI"), from the chapters' order. An added
        // number goes where it is printed, right of "Chương" (a scan with no ink there drops "I" or "II": ReadScan).
        foreach (var fix in ChapterNumbers.Find(corrected))
        {
            var (words, line) = lines[fix.Line];
            var chapter = words[line[fix.Word]];
            if (fix.Replace)
            {
                words[line[fix.Word + 1]] = words[line[fix.Word + 1]] with { Text = fix.Number };
                continue;
            }
            // Bold Times: "I" 0.39 em, "V" 0.72 em, "X" 0.72 em; a space 0.25 em.
            var left = chapter.Right + 0.25 * chapter.Size;
            var width = fix.Number.Sum(c => c == 'I' ? 0.39 : 0.72) * chapter.Size;
            words.Add(chapter with { Text = fix.Number, Left = left, Right = left + width });
        }
    }

    /// <summary>
    /// The recognized words of a page as lines (indexes into <paramref name="words"/>), top to bottom, each left to
    /// right: words on one baseline (within a third of their size), split where the gap is wide (two columns).
    /// </summary>
    private static List<List<int>> RecognizedLines(List<TextWord> words)
    {
        var rows = new List<List<int>>();
        foreach (var i in Enumerable.Range(0, words.Count).Where(i => words[i].Recognized).OrderByDescending(i => words[i].Baseline))
        {
            var row = rows.FirstOrDefault(r => Math.Abs(words[r[0]].Baseline - words[i].Baseline) <= 0.3 * words[r[0]].Size);
            if (row is null)
                rows.Add([i]);
            else
                row.Add(i);
        }
        var lines = new List<List<int>>();
        foreach (var row in rows)
        {
            row.Sort((a, b) => words[a].Left.CompareTo(words[b].Left));
            var current = new List<int> { row[0] };
            foreach (var i in row.Skip(1))
            {
                if (words[i].Left - words[current[^1]].Right > 2.5 * Math.Max(words[i].Size, words[current[^1]].Size))
                {
                    lines.Add(current);
                    current = [];
                }
                current.Add(i);
            }
            lines.Add(current);
        }
        return lines;
    }
}
