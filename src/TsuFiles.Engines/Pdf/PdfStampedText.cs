// The text of signature and form fields as page content, for PdfDocumentReader.Stamps.
//
// Vietnamese signing tools write the number and the day of a signed document as fields of their own ("Số: 125 /TM-…"),
// whose appearance is nothing but text. PdfPig reads the text of a page's content only. Here a small PDF of one page is
// written in memory that draws just those appearances, each at its field's place: read like any page, it gives the
// stamped words with their fonts and places. The user's file is never changed.
//
// The file is not trusted. Only the objects those appearances use are looked at, through the document PdfPig has open
// (which ends at objects nested too deep instead of overflowing the stack), and every stream is unpacked here, within
// limits, and written unpacked: nothing in the small PDF can grow when it is read.

using System.Globalization;
using System.IO.Compression;
using System.Text;
using UglyToad.PdfPig.Annotations;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Tokenization.Scanner;
using UglyToad.PdfPig.Tokens;
using UglyToad.PdfPig.Writer;

namespace TsuFiles.Engines.Pdf;

/// <summary>Reads the fields of one document; the limits hold for all its pages together.</summary>
internal sealed class PdfStampedText(IPdfTokenScanner scanner)
{
    /// <summary>Forms nested deeper are no field's appearance (signing tools nest three).</summary>
    private const int MaxDepth = 6;

    /// <summary>Largest appearance (bytes, unpacked): a number and a date take a few hundred.</summary>
    private const int MaxAppearance = 256 * 1024;

    /// <summary>Largest stream an appearance uses (bytes, unpacked): a whole font.</summary>
    private const int MaxStream = 32 * 1024 * 1024;

    /// <summary>Fields per page, at most.</summary>
    private const int MaxFields = 200;

    /// <summary>Objects copied per page, at most.</summary>
    private const int MaxObjects = 5000;

    /// <summary>
    /// Forms looked into per document, at most, one drawn again counting again: forms that draw each other many times over
    /// grow to millions within <see cref="MaxDepth"/> levels.
    /// </summary>
    private int _forms = 2000;

    /// <summary>Bytes of appearances (unpacked) left to read in this document, one drawn again counting again.</summary>
    private int _drawn = 4 * 1024 * 1024;

    /// <summary>Bytes of streams (unpacked) left to copy in this document.</summary>
    private int _copied = 128 * 1024 * 1024;

    /// <summary>
    /// Numbers, names and other tokens left to copy in this document, one copied again (a font used on every page)
    /// counting again: a whole font's table of widths has a few thousand.
    /// </summary>
    private int _tokens = 1_000_000;

    private readonly Dictionary<StreamToken, byte[]?> _contents = new(ReferenceEqualityComparer.Instance);

    /// <summary>What the annotations of a page are.</summary>
    /// <param name="Pdf">A PDF with one page like it that draws the fields of <paramref name="Text"/> and nothing else.</param>
    /// <param name="Text">Places in the page's list of annotations of the fields that are text and nothing else.</param>
    /// <param name="Pictures">Places of the annotations that draw anything more.</param>
    internal sealed record Stamps(byte[] Pdf, HashSet<int> Text, HashSet<int> Pictures);

    /// <summary>Whether an annotation is shown and draws something of its own (links are read with the words).</summary>
    internal static bool IsDrawn(Annotation annotation) =>
        annotation.HasNormalAppearance && annotation.Type is not (AnnotationType.Link or AnnotationType.Popup)
        && (annotation.Flags & (AnnotationFlags.Hidden | AnnotationFlags.NoView | AnnotationFlags.Invisible)) == 0;

    /// <summary>
    /// The fields among <paramref name="annotations"/> of <paramref name="page"/> that are text, or null when there are none
    /// (or they cannot be read: they stay pictures).
    /// </summary>
    public Stamps? Read(Page page, IReadOnlyList<Annotation> annotations)
    {
        try
        {
            var content = new StringBuilder();
            var forms = new Dictionary<NameToken, IToken>();
            var (texts, pictures) = (new HashSet<int>(), new HashSet<int>());
            for (var i = 0; i < annotations.Count; i++)
            {
                if (!IsDrawn(annotations[i]))
                    continue;
                var dictionary = annotations[i].AnnotationDictionary;
                if (Resolve(Get(dictionary, "AP")) is not DictionaryToken states || Get(states, "N") is not { } normal
                    || Resolve(normal) is not StreamToken appearance || !TextOnly(appearance, 0, out var text))
                {
                    pictures.Add(i);
                    continue;
                }
                if (!text)
                    continue; // an empty signature field
                if (annotations[i].Type != AnnotationType.Widget || texts.Count >= MaxFields
                    || Placement(dictionary, appearance.StreamDictionary) is not { } matrix)
                {
                    pictures.Add(i);
                    continue;
                }
                texts.Add(i);
                var name = string.Create(CultureInfo.InvariantCulture, $"TsuStamp{forms.Count}");
                forms[NameToken.Create(name)] = normal;
                content.Append("q ").AppendJoin(' ', matrix.Select(v => v.ToString("0.#####", CultureInfo.InvariantCulture)))
                    .Append(" cm /").Append(name).Append(" Do Q\n");
            }
            return texts.Count == 0 ? null : new Stamps(new Copy(this).Write(page, forms, content.ToString()), texts, pictures);
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not OutOfMemoryException)
        {
            return null; // broken or unusual
        }
    }

    private static IToken? Get(DictionaryToken dictionary, string name) =>
        dictionary.TryGet(NameToken.Create(name), out var value) ? value : null;

    /// <summary>The object behind a reference (or a reference to a reference).</summary>
    private IToken? Resolve(IToken? token)
    {
        for (var i = 0; token is IndirectReferenceToken reference; i++)
            token = i < 10 ? scanner.Get(reference.Data)?.Data : null;
        return token;
    }

    /// <summary>The matrix that puts the appearance's box (/BBox turned by /Matrix) into the field's rectangle (ISO 32000, 12.5.5).</summary>
    private double[]? Placement(DictionaryToken field, DictionaryToken appearance)
    {
        if (Numbers(Get(field, "Rect"), 4) is not { } rect || Numbers(Get(appearance, "BBox"), 4) is not { } box)
            return null;
        var m = Numbers(Get(appearance, "Matrix"), 6) ?? [1, 0, 0, 1, 0, 0];
        (double X, double Y)[] corners = [(box[0], box[1]), (box[2], box[1]), (box[0], box[3]), (box[2], box[3])];
        var turned = corners.Select(c => (X: m[0] * c.X + m[2] * c.Y + m[4], Y: m[1] * c.X + m[3] * c.Y + m[5])).ToList();
        var (left, bottom) = (turned.Min(c => c.X), turned.Min(c => c.Y));
        var (width, height) = (turned.Max(c => c.X) - left, turned.Max(c => c.Y) - bottom);
        if (!(width > 0 && height > 0))
            return null;
        var (scaleX, scaleY) = (Math.Abs(rect[2] - rect[0]) / width, Math.Abs(rect[3] - rect[1]) / height);
        double[] matrix = [scaleX, 0, 0, scaleY, Math.Min(rect[0], rect[2]) - left * scaleX, Math.Min(rect[1], rect[3]) - bottom * scaleY];
        return matrix.All(double.IsFinite) ? matrix : null;
    }

    /// <summary>
    /// A box of a page as the file has it, or null when it has none. PdfPig takes a /MediaBox from the pages above, but
    /// not a /CropBox: the small PDF must be cut as PdfPig cuts the page, or the stamped words move off their fields.
    /// <see cref="Page.MediaBox"/> and <see cref="Page.CropBox"/> are the page as shown: turned, scaled and moved to the origin.
    /// </summary>
    private double[]? PageBox(Page page, string name)
    {
        var dictionary = page.Dictionary;
        for (var i = 0; dictionary is not null && i < 64; i++)
        {
            if (Get(dictionary, name) is { } box)
                return Numbers(box, 4);
            dictionary = name == "CropBox" ? null : Resolve(Get(dictionary, "Parent")) as DictionaryToken;
        }
        return null;
    }

    private double[]? Numbers(IToken? item, int count)
    {
        if (Resolve(item) is not ArrayToken array || array.Length != count)
            return null;
        var numbers = array.Data.Select(Resolve).OfType<NumericToken>().Select(n => n.Double).ToArray();
        return numbers.Length == count ? numbers : null;
    }

    /// <summary>
    /// Whether a form draws text and nothing else: no picture, shading, line or area, in it or in the forms it draws.
    /// <paramref name="text"/>: it does show text (an empty signature field has an appearance too).
    /// </summary>
    private bool TextOnly(StreamToken form, int depth, out bool text)
    {
        text = false;
        if (depth > MaxDepth || --_forms < 0)
            return false;
        if (!_contents.TryGetValue(form, out var content))
            _contents[form] = content = Unpack(form, MaxAppearance);
        if (content is null || (_drawn -= content.Length) < 0)
            return false;
        var operators = Operators(content);
        if (operators.Overlaps(["f", "F", "f*", "B", "B*", "b", "b*", "S", "s", "sh", "BI"]))
            return false;
        text = operators.Overlaps(["Tj", "TJ", "'", "\""]);
        if (Resolve(Get(form.StreamDictionary, "Resources")) is not DictionaryToken resources
            || Resolve(Get(resources, "XObject")) is not DictionaryToken inner)
            return true;
        foreach (var item in inner.Data.Values)
        {
            if (Resolve(item) is not StreamToken part || Resolve(Get(part.StreamDictionary, "Subtype")) is not NameToken { Data: "Form" }
                || !TextOnly(part, depth + 1, out var more))
                return false;
            text |= more;
        }
        return true;
    }

    /// <summary>The bytes of a stream stored as it is or deflated once, or null when it is longer or packed another way.</summary>
    private byte[]? Unpack(StreamToken stream, int limit)
    {
        var filter = Resolve(Get(stream.StreamDictionary, "Filter"));
        if (filter is ArrayToken { Length: <= 1 } filters)
            filter = filters.Length == 0 ? null : Resolve(filters[0]);
        if (filter is null or NullToken)
            return stream.Data.Length <= limit ? stream.Data.ToArray() : null;
        if (filter is not NameToken { Data: "FlateDecode" } || Resolve(Get(stream.StreamDictionary, "DecodeParms")) is not (null or NullToken))
            return null;
        using var packed = new MemoryStream(stream.Data.ToArray(), writable: false);
        using var zlib = new ZLibStream(packed, CompressionMode.Decompress);
        using var output = new MemoryStream();
        var buffer = new byte[16 * 1024];
        while (zlib.Read(buffer) is var read and > 0)
        {
            if (output.Length + read > limit)
                return null;
            output.Write(buffer, 0, read);
        }
        return output.ToArray();
    }

    /// <summary>The small PDF: the objects the fields use, numbered anew.</summary>
    private sealed class Copy(PdfStampedText source)
    {
        private readonly MemoryStream _output = new();
        private readonly List<long> _places = [];
        private readonly Dictionary<IndirectReference, int> _numbers = [];
        private readonly Queue<(int Number, IndirectReference From)> _waiting = new();

        public byte[] Write(Page page, Dictionary<NameToken, IToken> forms, string content)
        {
            Text("%PDF-1.7\n");
            var (catalog, pages, sheet, contents) = (Next(), Next(), Next(), Next());
            var unit = source.Resolve(Get(page.Dictionary, "UserUnit")) as NumericToken ?? new NumericToken(1);
            Object(catalog, Entries(("Type", NameToken.Create("Catalog")), ("Pages", Reference(pages))));
            Object(pages, Entries(("Type", NameToken.Create("Pages")), ("Count", new NumericToken(1)), ("Kids", new ArrayToken([Reference(sheet)]))));
            var entries = new List<(string, IToken)>
            {
                ("Type", NameToken.Create("Page")), ("Parent", Reference(pages)), ("Rotate", new NumericToken(page.Rotation.Value)), ("UserUnit", unit),
                ("Contents", Reference(contents)), ("Resources", Entries(("XObject", Renumbered(new DictionaryToken(forms))))),
            };
            foreach (var name in new[] { "MediaBox", "CropBox" })
            {
                if (source.PageBox(page, name) is { } box)
                    entries.Add((name, new ArrayToken([.. box.Select(v => new NumericToken(v))])));
            }
            Object(sheet, Entries([.. entries]));
            Object(contents, new StreamToken(Entries(("Length", new NumericToken(content.Length))), Encoding.ASCII.GetBytes(content)));
            while (_waiting.TryDequeue(out var next))
                Object(next.Number, Copied(source.Resolve(new IndirectReferenceToken(next.From))));

            var start = _output.Position;
            Text(string.Create(CultureInfo.InvariantCulture, $"xref\n0 {_places.Count + 1}\n0000000000 65535 f \n"));
            foreach (var place in _places)
                Text(string.Create(CultureInfo.InvariantCulture, $"{place:0000000000} 00000 n \n"));
            Text(string.Create(CultureInfo.InvariantCulture, $"trailer\n<</Size {_places.Count + 1}/Root {catalog} 0 R>>\nstartxref\n{start}\n%%EOF\n"));
            return _output.ToArray();
        }

        private IToken Copied(IToken? token)
        {
            if (token is not StreamToken stream)
                return token is null ? NullToken.Instance : Renumbered(token);
            var data = source.Unpack(stream, Math.Min(MaxStream, source._copied))
                ?? throw new InvalidDataException("A stream of a field is too long or packed in an unusual way.");
            source._copied -= data.Length;
            var kept = stream.StreamDictionary.Data.Where(e => e.Key is not ("Filter" or "DecodeParms" or "Length"))
                .ToDictionary(e => NameToken.Create(e.Key), e => e.Value);
            kept[NameToken.Create("Length")] = new NumericToken(data.Length);
            return new StreamToken((DictionaryToken)Renumbered(new DictionaryToken(kept)), data);
        }

        /// <summary>A token whose references lead to the copies (nested no deeper than PdfPig reads).</summary>
        private IToken Renumbered(IToken token)
        {
            if (--source._tokens < 0)
                throw new InvalidDataException("The fields use too many tokens.");
            switch (token)
            {
                case IndirectReferenceToken reference:
                    if (!_numbers.TryGetValue(reference.Data, out var number))
                    {
                        _numbers[reference.Data] = number = Next();
                        _waiting.Enqueue((number, reference.Data));
                    }
                    return Reference(number);
                case ArrayToken array:
                    return new ArrayToken([.. array.Data.Select(Renumbered)]);
                case DictionaryToken dictionary:
                    // A way back to the pages or the form's fields would copy the whole document.
                    return new DictionaryToken(dictionary.Data
                        .Where(e => e.Key is not ("Parent" or "P" or "StructParent" or "StructParents" or "PieceInfo" or "Metadata"))
                        .ToDictionary(e => NameToken.Create(e.Key), e => Renumbered(e.Value)));
                default:
                    return token;
            }
        }

        private int Next()
        {
            if (_places.Count >= MaxObjects)
                throw new InvalidDataException("A field uses too many objects.");
            _places.Add(0);
            return _places.Count;
        }

        private void Object(int number, IToken token)
        {
            _places[number - 1] = _output.Position;
            Text(string.Create(CultureInfo.InvariantCulture, $"{number} 0 obj\n"));
            TokenWriter.Instance.WriteToken(token, _output);
            Text("\nendobj\n");
        }

        private void Text(string text) => _output.Write(Encoding.ASCII.GetBytes(text));

        private static IndirectReferenceToken Reference(int number) => new(new IndirectReference(number, 0));

        private static DictionaryToken Entries(params (string Name, IToken Value)[] entries) =>
            new(entries.ToDictionary(e => NameToken.Create(e.Name), e => e.Value));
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
