// Justified lines for rhwp (TG5), measured against Word on Vietnamese official letters.
//
// - rhwp counts the space a line is broken at as part of the line: justified lines ended one space (a quarter em)
//   before the margin, and a word that just fits went to the next line. The right margin gives that space back.
//
// Squeezing the spaces as well (hh:paraPr condense) is left out: Word does not, and on the sample letters 10-25 % fitted
// one word too many on some lines, and a page less.

using System.Globalization;
using System.Xml.Linq;

namespace TsuFiles.Engines.Hwp;

internal static partial class RhwpInput
{
    /// <summary>
    /// Makes justified paragraphs break where Word breaks them (see the file comment). Only paragraphs without stored
    /// lines (written by TsuFiles) and without CJK text. True when something changed.
    /// </summary>
    internal static bool FitJustifiedLines(XDocument section, XDocument header, Func<string, InstalledFont?> lookup)
    {
        var paraProperties = header.Descendants().FirstOrDefault(e => e.Name.LocalName == "paraProperties");
        if (paraProperties is null)
            return false;
        var shapes = paraProperties.Elements().Where(e => e.Name.LocalName == "paraPr").ToDictionary(e => (string?)e.Attribute("id") ?? "");
        var characters = header.Descendants().Where(e => e.Name.LocalName == "charPr").ToDictionary(e => (string?)e.Attribute("id") ?? "");
        var latin = header.Descendants().FirstOrDefault(e => e.Name.LocalName == "fontface" && (string?)e.Attribute("lang") == "LATIN")?
            .Elements().Where(e => e.Name.LocalName == "font")
            .ToDictionary(e => (string?)e.Attribute("id") ?? "", e => (string?)e.Attribute("face") ?? "") ?? [];
        var nextId = shapes.Keys.Select(k => int.TryParse(k, out var id) ? id : 0).DefaultIfEmpty(-1).Max() + 1;
        var fitted = new Dictionary<(string Id, int Space), string>();
        var changed = false;

        foreach (var paragraph in section.Descendants().Where(e => e.Name.LocalName == "p" && Child(e, "linesegarray") is null))
        {
            var id = (string?)paragraph.Attribute("paraPrIDRef") ?? "";
            if (!shapes.TryGetValue(id, out var shape) || (string?)Child(shape, "align")?.Attribute("horizontal") != "JUSTIFY")
                continue;
            var runs = paragraph.Elements().Where(e => e.Name.LocalName == "run")
                .Select(r => (Shape: (string?)r.Attribute("charPrIDRef") ?? "", Text: string.Concat(r.Elements().Where(e => e.Name.LocalName == "t").Select(t => t.Value))))
                .Where(r => r.Text.Length > 0).ToList();
            var spaced = runs.Where(r => r.Text.Contains(' ')).ToList();
            if (spaced.Count == 0 || runs.Any(r => r.Text.Any(IsCjk)) || !characters.TryGetValue(spaced.MaxBy(r => r.Text.Length).Shape, out var character))
                continue;

            var face = latin.GetValueOrDefault((string?)Child(character, "fontRef")?.Attribute("latin") ?? "");
            var em = face is { Length: > 0 } && lookup(face) is { Usable: true } font ? Width(font, character, ' ') ?? 0.25 : 0.25;
            var space = (int)Math.Round((Number(character, "height") ?? 1000) * em); // 1/100 pt = HWPUNIT
            if (!fitted.TryGetValue((id, space), out var newId))
            {
                var copy = new XElement(shape);
                newId = (nextId++).ToString(CultureInfo.InvariantCulture);
                copy.SetAttributeValue("id", newId);
                foreach (var right in copy.Descendants().Where(e => e.Name.LocalName == "right" && e.Parent?.Name.LocalName == "margin"))
                {
                    // 한글 writes the margins doubled in hp:default (hp:case holds the real values).
                    var doubled = right.Ancestors().Any(a => a.Name.LocalName == "default");
                    right.SetAttributeValue("value", (Number(right, "value") ?? 0) - (doubled ? 2 * space : space));
                }
                paraProperties.Add(copy);
                fitted[(id, space)] = newId;
            }
            paragraph.SetAttributeValue("paraPrIDRef", newId);
            changed = true;
        }
        if (changed)
            paraProperties.SetAttributeValue("itemCnt", paraProperties.Elements().Count(e => e.Name.LocalName == "paraPr"));
        return changed;
    }

    private static bool IsCjk(char c) =>
        c is >= 'ᄀ' and <= 'ᇿ' or >= '⺀' and <= '퟿' or >= '豈' and <= '﫿' or >= '＀' and <= '￯';
}
