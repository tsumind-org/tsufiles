// General punctuation for rhwp (TG5), measured against Word on Vietnamese official letters.
//
// rhwp draws curly quotes, en and em dashes, • and … with the HANGUL slot's font, which a DOCX fills with its East Asian font (Calibri,
// Segoe UI): Word draws them with the Latin font unless the text is East Asian. Dot leaders ("Phòng ……………") came out
// 30 % short and lines broke elsewhere than in Word. In text without Hangul, Han or kana they get a run of their own
// whose HANGUL font is the Latin one.
//
// rhwp 0.8.7 also lays "…" out half an em wide in Arial and in Times New Roman (regular, bold, bold italic; italic is
// right), where the fonts draw a whole em, so the dots ran into each other: letter spacing makes up the difference.

using System.Globalization;
using System.Xml.Linq;

namespace TsuFiles.Engines.Hwp;

internal static partial class RhwpInput
{
    private const string LatinPunctuation = "“”‘’\u2013\u2014•…";

    /// <summary>rhwp's width for "…" in the fonts it gets wrong, in em.</summary>
    private const double EllipsisGuess = 0.5;

    /// <summary>
    /// Draws general punctuation with the Latin font, as Word does (see the file comment). Only paragraphs without
    /// stored lines (written by TsuFiles) in a document without CJK text. True when something changed.
    /// </summary>
    internal static bool UseLatinPunctuation(XDocument header, IReadOnlyList<XDocument> sections, Func<string, InstalledFont?> lookup)
    {
        var paragraphs = sections.SelectMany(s => s.Descendants()).Where(e => e.Name.LocalName == "p" && Child(e, "linesegarray") is null).ToList();
        if (sections.Any(s => s.Descendants().Any(e => e.Name.LocalName == "t" && e.Value.Any(IsCjk))))
            return false;
        var charProperties = header.Descendants().FirstOrDefault(e => e.Name.LocalName == "charProperties");
        var faces = header.Descendants().Where(e => e.Name.LocalName == "fontface")
            .ToDictionary(e => (string?)e.Attribute("lang") ?? "");
        if (charProperties is null || !faces.TryGetValue("LATIN", out var latin) || !faces.TryGetValue("HANGUL", out var hangul))
            return false;
        var shapes = charProperties.Elements().Where(e => e.Name.LocalName == "charPr").ToDictionary(e => (string?)e.Attribute("id") ?? "");
        var nextId = shapes.Keys.Select(k => int.TryParse(k, out var id) ? id : 0).DefaultIfEmpty(-1).Max() + 1;
        var added = new Dictionary<(string Id, bool Ellipsis), string?>();

        string? ShapeFor(string id, char c)
        {
            if (!LatinPunctuation.Contains(c) || !shapes.TryGetValue(id, out var shape) || Child(shape, "fontRef") is not { } reference)
                return null;
            var ellipsis = c == '…';
            if (added.TryGetValue((id, ellipsis), out var known))
                return known;

            var latinFont = latin.Elements().FirstOrDefault(f => (string?)f.Attribute("id") == (string?)reference.Attribute("latin"));
            var face = (string?)latinFont?.Attribute("face");
            if (latinFont is null || face is not { Length: > 0 } || lookup(face) is not { Usable: true } font)
                return added[(id, ellipsis)] = null;

            var current = Number(Child(shape, "spacing"), "hangul") ?? 0;
            var spacing = current;
            var upright = Child(shape, "italic") is null || Child(shape, "bold") is not null;
            if (ellipsis && (face == "Arial" || face == "Times New Roman" && upright) && Width(font, shape, c) is { } real && real > EllipsisGuess + 0.05)
                spacing = Math.Clamp((int)Math.Round(real / EllipsisGuess * (100 + current)) - 100, -50, 200);

            var sameFace = hangul.Elements().FirstOrDefault(f => (string?)f.Attribute("face") == face);
            if (spacing == current && (string?)sameFace?.Attribute("id") == (string?)reference.Attribute("hangul") && sameFace is not null)
                return added[(id, ellipsis)] = null; // already drawn as Word draws it
            if (sameFace is null)
            {
                sameFace = new XElement(latinFont);
                sameFace.SetAttributeValue("id", hangul.Elements().Count().ToString(CultureInfo.InvariantCulture));
                hangul.Add(sameFace);
                hangul.SetAttributeValue("fontCnt", hangul.Elements().Count());
            }

            var copy = new XElement(shape);
            var newId = (nextId++).ToString(CultureInfo.InvariantCulture);
            copy.SetAttributeValue("id", newId);
            Child(copy, "fontRef")!.SetAttributeValue("hangul", (string?)sameFace.Attribute("id"));
            if (spacing != current && Child(copy, "spacing") is { } element)
                element.SetAttributeValue("hangul", spacing);
            charProperties.Add(copy);
            return added[(id, ellipsis)] = newId;
        }

        var changed = false;
        foreach (var run in paragraphs.SelectMany(p => p.Elements().Where(e => e.Name.LocalName == "run")).ToList())
        {
            var id = (string?)run.Attribute("charPrIDRef") ?? "";
            if (!run.Elements().Any(e => e.Name.LocalName == "t" && e.Value.Any(c => ShapeFor(id, c) is not null)))
                continue;
            run.ReplaceWith(SplitRun(run, c => ShapeFor(id, c)));
            changed = true;
        }
        if (changed)
            charProperties.SetAttributeValue("itemCnt", charProperties.Elements().Count(e => e.Name.LocalName == "charPr"));
        return changed;
    }
}
