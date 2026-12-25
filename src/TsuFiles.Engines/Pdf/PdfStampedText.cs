// The text of signature and form fields as page content, for PdfDocumentReader.Stamps.
//
// Vietnamese signing tools write the number and the day of a signed document as fields of their own ("Số: 125 /TM-…"),
// whose appearance is nothing but text. PdfPig reads the text of a page's content only. Here a copy of the PDF is made
// in memory whose pages draw just those appearances, each at its field's place: read like any page, it gives the
// stamped words with their fonts and places. The user's file is never changed.

using System.Globalization;
using System.Text;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace TsuFiles.Engines.Pdf;

internal static class PdfStampedText
{
    /// <summary>Larger files are not copied for this: their stamps stay pictures.</summary>
    private const int MaxBytes = 64 * 1024 * 1024;

    /// <summary>Forms nested deeper are no field's appearance (signing tools nest three).</summary>
    private const int MaxDepth = 6;

    /// <summary>
    /// Forms looked into per document, at most: forms that draw each other many times over grow to millions within
    /// <see cref="MaxDepth"/> levels.
    /// </summary>
    private const int MaxForms = 2000;

    /// <summary>Largest appearance (bytes, compressed): a number and a date take a few hundred.</summary>
    private const int MaxAppearance = 64 * 1024;

    /// <summary>Fields per page, at most.</summary>
    private const int MaxFields = 200;

    /// <summary>Hidden or not shown on the screen (bits 1, 2 and 6 of /F).</summary>
    private const int NotShown = 1 | 2 | 32;

    /// <summary>
    /// <paramref name="pdf"/> with every page drawing only the appearances of its fields that are text and nothing else,
    /// or null when there are none (or the file cannot be rewritten: the stamps stay pictures).
    /// </summary>
    public static byte[]? Extract(byte[] pdf)
    {
        if (pdf.Length > MaxBytes)
            return null;
        try
        {
            using var input = new MemoryStream(pdf, writable: false);
            using var document = PdfReader.Open(input, PdfDocumentOpenMode.Modify);
            var found = false;
            var forms = MaxForms;
            foreach (var page in document.Pages)
                found |= Keep(document, page, ref forms);
            if (!found)
                return null;
            using var output = new MemoryStream();
            document.Save(output, closeStream: false);
            return output.ToArray();
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not OutOfMemoryException)
        {
            return null; // encrypted, broken or unusual
        }
    }

    private static bool Keep(PdfDocument document, PdfPage page, ref int left)
    {
        var content = new StringBuilder();
        var forms = new PdfDictionary(document);
        if (PdfCompressor.Resolve(page.Elements["/Annots"]) is PdfArray annotations)
        {
            foreach (var item in annotations.Elements.Take(MaxFields))
            {
                if (PdfCompressor.Resolve(item) is not PdfDictionary field || field.Elements.GetName("/Subtype") != "/Widget"
                    || (field.Elements.GetInteger("/F") & NotShown) != 0
                    || PdfCompressor.Resolve(field.Elements["/AP"]) is not PdfDictionary states
                    || PdfCompressor.Resolve(states.Elements["/N"]) is not PdfDictionary { Stream: not null, Reference: { } reference } appearance
                    || !TextOnly(appearance, 0, ref left, out var text) || !text
                    || Placement(field, appearance) is not { } matrix)
                    continue;
                var name = string.Create(CultureInfo.InvariantCulture, $"/TsuStamp{forms.Elements.Count}");
                forms.Elements[name] = reference;
                content.Append("q ").AppendJoin(' ', matrix.Select(v => v.ToString("0.#####", CultureInfo.InvariantCulture)))
                    .Append(" cm ").Append(name).Append(" Do Q\n");
            }
        }
        var resources = new PdfDictionary(document);
        resources.Elements["/XObject"] = forms;
        page.Elements["/Resources"] = resources;
        page.Elements.Remove("/Annots");
        var stream = new PdfDictionary(document);
        document.Internals.AddObject(stream);
        stream.CreateStream(Encoding.ASCII.GetBytes(content.ToString()));
        page.Elements["/Contents"] = stream.Reference;
        return forms.Elements.Count > 0;
    }

    /// <summary>The matrix that puts the appearance's box (/BBox turned by /Matrix) into the field's rectangle (ISO 32000, 12.5.5).</summary>
    private static double[]? Placement(PdfDictionary field, PdfDictionary appearance)
    {
        if (Numbers(field.Elements["/Rect"], 4) is not { } rect || Numbers(appearance.Elements["/BBox"], 4) is not { } box)
            return null;
        var m = Numbers(appearance.Elements["/Matrix"], 6) ?? [1, 0, 0, 1, 0, 0];
        (double X, double Y)[] corners = [(box[0], box[1]), (box[2], box[1]), (box[0], box[3]), (box[2], box[3])];
        var turned = corners.Select(c => (X: m[0] * c.X + m[2] * c.Y + m[4], Y: m[1] * c.X + m[3] * c.Y + m[5])).ToList();
        var (left, bottom) = (turned.Min(c => c.X), turned.Min(c => c.Y));
        var (width, height) = (turned.Max(c => c.X) - left, turned.Max(c => c.Y) - bottom);
        if (width <= 0 || height <= 0)
            return null;
        var (scaleX, scaleY) = (Math.Abs(rect[2] - rect[0]) / width, Math.Abs(rect[3] - rect[1]) / height);
        return [scaleX, 0, 0, scaleY, Math.Min(rect[0], rect[2]) - left * scaleX, Math.Min(rect[1], rect[3]) - bottom * scaleY];
    }

    private static double[]? Numbers(PdfItem? item, int count)
    {
        if (PdfCompressor.Resolve(item) is not PdfArray array || array.Elements.Count != count)
            return null;
        return [.. Enumerable.Range(0, count).Select(i => array.Elements.GetReal(i))];
    }

    /// <summary>
    /// Whether a form draws text and nothing else: no picture, shading, line or area, in it or in the forms it draws.
    /// <paramref name="text"/>: it does show text (an empty signature field has an appearance too).
    /// </summary>
    private static bool TextOnly(PdfDictionary form, int depth, ref int left, out bool text)
    {
        text = false;
        if (depth > MaxDepth || --left < 0 || form.Stream!.Length > MaxAppearance)
            return false;
        var operators = Operators(form.Stream!.UnfilteredValue);
        if (operators.Overlaps(["f", "F", "f*", "B", "B*", "b", "b*", "S", "s", "sh", "BI"]))
            return false;
        text = operators.Overlaps(["Tj", "TJ", "'", "\""]);
        if (PdfCompressor.Resolve(form.Elements["/Resources"]) is not PdfDictionary resources
            || PdfCompressor.Resolve(resources.Elements["/XObject"]) is not PdfDictionary inner)
            return true;
        foreach (var key in inner.Elements.Keys)
        {
            if (PdfCompressor.Resolve(inner.Elements[key]) is not PdfDictionary { Stream: not null } part
                || part.Elements.GetName("/Subtype") != "/Form" || !TextOnly(part, depth + 1, ref left, out var more))
                return false;
            text |= more;
        }
        return true;
    }

    private const string Delimiters = "()<>[]{}/%";

    private static bool IsRegular(byte b) => b > 32 && !Delimiters.Contains((char)b, StringComparison.Ordinal);

    /// <summary>The operators (and other bare words) of a content stream, without what stands in strings, names and comments.</summary>
    private static HashSet<string> Operators(byte[] content)
    {
        var found = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < content.Length; i++)
        {
            var start = i;
            while (i < content.Length && IsRegular(content[i]))
                i++;
            if (i > start)
                found.Add(Encoding.Latin1.GetString(content, start, i - start));
            if (i >= content.Length)
                break;
            switch ((char)content[i])
            {
                case '(':
                    for (var open = 1; open > 0 && ++i < content.Length;)
                    {
                        if (content[i] == '\\')
                            i++;
                        else if (content[i] == '(')
                            open++;
                        else if (content[i] == ')')
                            open--;
                    }
                    break;
                case '<' when i + 1 < content.Length && content[i + 1] == '<':
                    i++;
                    break;
                case '<':
                    while (i < content.Length && content[i] != '>')
                        i++;
                    break;
                case '%':
                    while (i + 1 < content.Length && content[i + 1] is not (10 or 13))
                        i++;
                    break;
                case '/':
                    while (i + 1 < content.Length && IsRegular(content[i + 1]))
                        i++;
                    break;
            }
        }
        return found;
    }
}
