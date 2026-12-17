// Tone and vowel marks of recognized Vietnamese, put right from the document's own text.
//
// A scan at 150 dpi (the usual "signed" copy of a decree) gives Tesseract capitals about 20 pixels tall; their marks
// sit in the few pixels between two lines, and bold capitals lose them most: "TỔ CHỨC" comes out "TÔ CHỨC", "TỎ"
// or "TÓ", "PHỐ" as "PHÓ", "CƯ" as "CU", "LẤY" as "LẪY". The same words in the body (lower case, regular weight) are
// read right far more often, and an administrative document says the same things many times ("tổ dân phố", "cộng
// đồng dân cư", "lấy ý kiến"). So the document's own lower-case words are its dictionary: for each recognized word,
// the forms of it that differ only in marks (same letters once marks are taken off, "đ" read as "d") and that the
// body uses are its candidates, and the one whose neighbours on its line follow and precede it most often in the
// body wins - when it does so by far (four times the evidence of the word as read, from at least two pairs). Nothing
// comes from outside the document: a word whose skeleton the body never uses, or a pair the body never has, stays.
// Measured on 59/2023/NĐ-CP (29 scanned pages, 150 dpi): words wrong on page 2 8.5% -> 1.9%.

using System.Globalization;
using System.Text;

namespace TsuFiles.Engines.Ocr;

/// <summary>Puts right the marks of recognized words from the pairs of words a document uses (see file header).</summary>
internal static class RecognizedAccents
{
    /// <summary>How many times more often the chosen form's pairs occur than the word's as read (ratio of the products).</summary>
    private const double Margin = 4;

    /// <summary>The fewest times the chosen form must occur beside one of its neighbours.</summary>
    private const int LeastEvidence = 2;

    /// <summary>Added to each count, so a pair never seen weighs little rather than nothing.</summary>
    private const double Smoothing = 0.25;

    /// <summary>Rounds of correction: a word fixed in one round is a sound neighbour in the next ("TỎ DẪN PHÓ ĐÈ").</summary>
    private const int Rounds = 3;

    /// <summary>
    /// The words of <paramref name="lines"/> (each a line of recognized words, left to right, of the whole document)
    /// with their marks put right; same shape as <paramref name="lines"/>. A word keeps the punctuation around it and
    /// its case (all capitals, a capital first, or lower case).
    /// </summary>
    public static string[][] Correct(IReadOnlyList<IReadOnlyList<string>> lines)
    {
        var current = lines.Select(l => l.Select(w => w.Normalize(NormalizationForm.FormC)).ToArray()).ToArray();
        var model = new Model(current);
        for (var round = 0; round < Rounds; round++)
        {
            var changed = false;
            foreach (var line in current)
                changed |= model.CorrectLine(line);
            if (!changed)
                break;
        }
        return current;
    }

    /// <summary>A word as written: what comes before its letters, its letters, what comes after; null when not a word.</summary>
    internal static (string Lead, string Core, string Tail)? Split(string token)
    {
        var start = 0;
        while (start < token.Length && !char.IsLetter(token[start]))
            start++;
        var end = token.Length;
        while (end > start && !char.IsLetter(token[end - 1]))
            end--;
        if (start == end)
            return null;
        for (var i = start; i < end; i++)
            if (!char.IsLetter(token[i]) && CharUnicodeInfo.GetUnicodeCategory(token[i]) != UnicodeCategory.NonSpacingMark)
                return null; // "59/2023/NĐ-CP", "Ì1", "e-mail": not one word
        for (var i = 0; i < start; i++)
            if (char.IsDigit(token[i]))
                return null;
        for (var i = end; i < token.Length; i++)
            if (char.IsDigit(token[i]))
                return null;
        return (token[..start], token[start..end], token[end..]);
    }

    /// <summary>The letters of a word in lower case without marks ("đ" as "d"): "TỔ" → "to", "Đường" → "duong".</summary>
    internal static string Skeleton(string word)
    {
        var sb = new StringBuilder(word.Length);
        foreach (var ch in word.ToLowerInvariant().Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark)
                continue;
            sb.Append(ch == 'đ' ? 'd' : ch);
        }
        return sb.ToString();
    }

    private static bool AllCapitals(string core) => core.Any(char.IsUpper) && !core.Any(char.IsLower);

    private static string InCaseOf(string core, string form) =>
        AllCapitals(core) ? form.ToUpperInvariant()
        : char.IsUpper(core[0]) ? char.ToUpperInvariant(form[0]) + form[1..]
        : form;

    private sealed class Model
    {
        private readonly Dictionary<(string, string), int> _pairs = [];
        private readonly Dictionary<string, int> _counts = [];
        private readonly Dictionary<string, HashSet<string>> _forms = [];

        /// <summary>Counts the words with a lower-case letter (the body's) and their pairs on a line.</summary>
        public Model(string[][] lines)
        {
            foreach (var line in lines)
            {
                string? previous = null;
                foreach (var token in line)
                {
                    if (Split(token) is not { } word || !word.Core.Any(char.IsLower))
                    {
                        previous = null;
                        continue;
                    }
                    var lower = word.Core.ToLowerInvariant();
                    _counts[lower] = _counts.GetValueOrDefault(lower) + 1;
                    var skeleton = Skeleton(lower);
                    if (!_forms.TryGetValue(skeleton, out var forms))
                        _forms[skeleton] = forms = [];
                    forms.Add(lower);
                    if (previous is not null && word.Lead.Length == 0)
                        _pairs[(previous, lower)] = _pairs.GetValueOrDefault((previous, lower)) + 1;
                    previous = word.Tail.Length == 0 ? lower : null;
                }
            }
        }

        private int Pair(string first, string second) => _pairs.GetValueOrDefault((first, second));

        /// <summary>Corrects the words of one line in place; true when a word changed.</summary>
        public bool CorrectLine(string[] line)
        {
            var parts = line.Select(Split).ToArray();
            var changed = false;
            for (var i = 0; i < line.Length; i++)
            {
                if (parts[i] is not { } word)
                    continue;
                var lower = word.Core.ToLowerInvariant();
                if (!_forms.TryGetValue(Skeleton(lower), out var forms) || forms.Count == 0 || (forms.Count == 1 && forms.Contains(lower)))
                    continue;
                // A neighbour counts only when nothing (a comma, a bracket) stands between it and the word.
                var before = i > 0 && parts[i - 1] is { } b && b.Tail.Length == 0 && word.Lead.Length == 0 ? b.Core.ToLowerInvariant() : null;
                var after = i + 1 < line.Length && parts[i + 1] is { } a && a.Lead.Length == 0 && word.Tail.Length == 0 ? a.Core.ToLowerInvariant() : null;
                if (before is null && after is null)
                    continue;

                var best = lower;
                var bestScore = Score(lower, before, after);
                foreach (var form in forms.Order(StringComparer.Ordinal))
                {
                    var score = Score(form, before, after);
                    if (score > bestScore || (score == bestScore && form != best && _counts.GetValueOrDefault(form) > _counts.GetValueOrDefault(best)))
                        (best, bestScore) = (form, score);
                }
                if (best == lower)
                    continue;
                var evidence = Math.Max(before is null ? 0 : Pair(before, best), after is null ? 0 : Pair(best, after));
                if (evidence < LeastEvidence || bestScore - Score(lower, before, after) < Math.Log(Margin))
                    continue;
                line[i] = word.Lead + InCaseOf(word.Core, best) + word.Tail;
                parts[i] = Split(line[i]);
                changed = true;
            }
            return changed;
        }

        /// <summary>The log of how often <paramref name="form"/> follows <paramref name="before"/> times how often it precedes <paramref name="after"/>.</summary>
        private double Score(string form, string? before, string? after) =>
            (before is null ? 0 : Math.Log(Pair(before, form) + Smoothing)) + (after is null ? 0 : Math.Log(Pair(form, after) + Smoothing));
    }
}
