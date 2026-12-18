// The Roman numbers of a recognized document's chapter headings, put right from their order.
//
// A decree's chapters are headed "Chương I", "Chương II", ... on a line of their own, centred and bold. On a 150 dpi
// scan Tesseract reads the word and often loses the number after it: "II" is two thin bars it may skip ("Chương"
// alone) or read as "H" ("Chương HI" for "III"). The chapters come in order, so the n-th heading is chapter n: when
// the numbers that were read all agree with their place (at least two of them), a missing or garbled one takes the
// number of its place. A heading whose number was read differently (a document that starts at chapter III, a missed
// heading) leaves the whole document as it was. Measured on 59/2023/NĐ-CP: "Chương" → "Chương II", "HI" → "III".

namespace TsuFiles.Engines.Ocr;

/// <summary>Puts right the numbers of chapter headings from their order (see file header).</summary>
internal static class ChapterNumbers
{
    /// <summary>The word that heads a chapter.</summary>
    private const string Chapter = "Chương";

    /// <summary>The fewest numbers read right, in their place, before the others are filled in.</summary>
    private const int LeastAgreeing = 2;

    /// <summary>A change: the number of the line at <see cref="Line"/>, the word after <see cref="Word"/> (its "Chương").</summary>
    /// <param name="Replace">The word after "Chương" is the garbled number and becomes <see cref="Number"/>; else it is added.</param>
    internal readonly record struct Fix(int Line, int Word, string Number, bool Replace);

    /// <summary>
    /// The numbers to put right in <paramref name="lines"/> (each a line of recognized words, left to right, of the
    /// whole document). A chapter heading is a line with the word "Chương" and nothing else but its number and marks
    /// of one letter (specks Tesseract read).
    /// </summary>
    public static List<Fix> Find(IReadOnlyList<IReadOnlyList<string>> lines)
    {
        var headings = new List<(int Line, int Word, string? Number)>();
        for (var n = 0; n < lines.Count; n++)
        {
            var line = lines[n];
            var at = -1;
            for (var k = 0; k < line.Count; k++)
            {
                if (line[k] == Chapter && at < 0)
                    at = k;
            }
            if (at < 0)
                continue;
            string? number = null;
            var heading = true;
            for (var k = 0; k < line.Count && heading; k++)
            {
                if (k == at)
                    continue;
                if (k == at + 1 && LooksLikeNumber(line[k]))
                    number = line[k];
                else if (line[k].Count(char.IsLetterOrDigit) > 1)
                    heading = false; // "Chương trình công tác …": a sentence, not a heading
            }
            if (heading)
                headings.Add((n, at, number));
        }

        var agreeing = 0;
        for (var i = 0; i < headings.Count; i++)
        {
            if (headings[i].Number is not { } read || !IsRoman(read))
                continue;
            if (read != Roman(i + 1))
                return []; // the numbers do not follow their order: nothing to go by
            agreeing++;
        }
        if (agreeing < LeastAgreeing)
            return [];

        var fixes = new List<Fix>();
        for (var i = 0; i < headings.Count; i++)
        {
            var (line, word, number) = headings[i];
            if (number is null)
                fixes.Add(new Fix(line, word, Roman(i + 1), Replace: false));
            else if (!IsRoman(number))
                fixes.Add(new Fix(line, word, Roman(i + 1), Replace: true));
        }
        return fixes;
    }

    /// <summary>A Roman number as recognition may garble it: its letters, bars and "H" for "II" ("HI", "Il", "1I").</summary>
    private static bool LooksLikeNumber(string word) =>
        word.Length is > 0 and <= 5 && word.All(c => c is 'I' or 'V' or 'X' or 'H' or 'l' or '1' or '|' or '!');

    /// <summary>A Roman number from 1 to 39 as written in headings.</summary>
    internal static bool IsRoman(string word) => Enumerable.Range(1, 39).Any(n => Roman(n) == word);

    internal static string Roman(int n)
    {
        var tens = new string('X', n / 10);
        string[] units = ["", "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX"];
        return tens + units[n % 10];
    }
}
