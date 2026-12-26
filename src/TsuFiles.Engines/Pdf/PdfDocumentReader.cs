// PDF → HDocument with PdfPig (Apache-2.0), so PDF → DOCX / HWPX / TXT needs no Word or LibreOffice.
//
// Every page's words (with their positions, fonts, sizes and colours) become lines, lines become paragraphs, and the
// paragraphs and pictures are put in reading order, also on two-column pages (PdfDocumentReader.Layout). Headings
// come from font sizes, bold / italic from the fonts, page size and margins from the page. Running headers and
// footers (also those that change with the chapter), page numbers and a logo repeated at the top or bottom of the
// pages are left out. A page without text (a scan) becomes the rendered page as a picture (PDFium via PDFtoImage), so
// the result is complete. With "Recognize text" (PdfOptions.Ocr) Tesseract reads the scans first, and their invisible
// OCR layer is the page's text (ReadWithOcrLayer).
//
// A page turned with /Rotate is read as it is shown: landscape pages that printer drivers (PScript5, Acrobat
// Distiller) write as a portrait page turned by 90° keep their text, tables and pictures. Only a page whose text runs
// sideways as shown (a portrait page turned in a viewer) has no lines to read and becomes the rendered page.
//
// Rows laid out with tab stops (a number, a label and a date far to the right) stay one line with tabs at the PDF's
// positions, and a line that ends early although the next line's first word would have fitted (an address) keeps its
// line break.
//
// Tables drawn with lines become tables (PdfDocumentReader.Tables). For documents (ReadLayout: DOCX, HWPX, ODT),
// blocks of text side by side without rules become tables without borders (PdfDocumentReader.LayoutTables: the heading
// and signature block of administrative documents) and the annotation layer (digital signatures, seals, filled form
// fields) floats in front of the text as pictures with transparency (PdfDocumentReader.Annotations). Not converted:
// other vector drawings on text pages, annotations without an appearance.
//
// This is the flowing layout. PDF → DOCX writes the exact layout by default (PdfDocumentReader.Exact: the page's
// drawing behind, the words at their place), which keeps the vector drawings too. A PDF whose scans were recognized is
// always read here, as an editable document: its tables, seals and signatures come from the scan's pixels
// (PdfDocumentReader.ScanLayout), and lines Tesseract wrote at the scan's slight angle are read like level ones.

using System.Text;
using System.Text.RegularExpressions;
using PDFtoImage;
using SkiaSharp;
using TsuFiles.Engines.Hwp.Hwpx;
using TsuFiles.Engines.Infrastructure;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.DocumentLayoutAnalysis.WordExtractor;
using UglyToad.PdfPig.Exceptions;
using UglyToad.PdfPig.Graphics.Colors;
using UglyToad.PdfPig.Tokens;

// PDFtoImage marks its API for the platforms PDFium ships for; TsuFiles only targets desktop platforms, all covered.
#pragma warning disable CA1416

namespace TsuFiles.Engines.Pdf;

/// <summary>Reads a PDF into the document model (HWPX / DOCX writers, plain text).</summary>
internal sealed partial class PdfDocumentReader
{
    /// <summary>Resolution of rendered scans and of pictures PdfPig cannot decode.</summary>
    private const int RenderDpi = 150;

    /// <summary>HWPUNIT per point.</summary>
    private const double Unit = 100;

    private static readonly Regex SubsetPrefix = new("^[A-Z]{6}\\+", RegexOptions.Compiled);

    /// <summary>PostScript names of common fonts → the family names Word and 한글 know.</summary>
    private static readonly Dictionary<string, string> KnownFonts = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Helvetica"] = "Arial",
        ["Arial"] = "Arial",
        ["ArialMT"] = "Arial",
        ["ArialNarrow"] = "Arial Narrow",
        ["Times"] = "Times New Roman",
        ["TimesNewRoman"] = "Times New Roman",
        ["TimesNewRomanPS"] = "Times New Roman",
        ["TimesNewRomanPSMT"] = "Times New Roman",
        ["Courier"] = "Courier New",
        ["CourierNew"] = "Courier New",
        ["CourierNewPS"] = "Courier New",
        ["CourierNewPSMT"] = "Courier New",
        ["MalgunGothic"] = "Malgun Gothic",
        ["SegoeUI"] = "Segoe UI",
        ["TrebuchetMS"] = "Trebuchet MS",
        ["CenturyGothic"] = "Century Gothic",
        ["BookAntiqua"] = "Book Antiqua",
        ["ComicSansMS"] = "Comic Sans MS",
        ["LucidaConsole"] = "Lucida Console",
        ["PalatinoLinotype"] = "Palatino Linotype",
        ["MicrosoftSansSerif"] = "Microsoft Sans Serif",
        // Fonts for scripts that need shaping, as Word and LibreOffice name them in PDFs.
        ["ArialUnicodeMS"] = "Arial Unicode MS",
        ["NirmalaUI"] = "Nirmala UI",
        ["NirmalaText"] = "Nirmala Text",
        ["LeelawadeeUI"] = "Leelawadee UI",
        ["KhmerUI"] = "Khmer UI",
        ["LaoUI"] = "Lao UI",
        ["MyanmarText"] = "Myanmar Text",
        ["IskoolaPota"] = "Iskoola Pota",
        ["TraditionalArabic"] = "Traditional Arabic",
        ["SimplifiedArabic"] = "Simplified Arabic",
        ["SimplifiedArabicFixed"] = "Simplified Arabic Fixed",
        ["ArabicTypesetting"] = "Arabic Typesetting",
        ["SakkalMajalla"] = "Sakkal Majalla",
        ["UrduTypesetting"] = "Urdu Typesetting",
        ["AngsanaNew"] = "Angsana New",
        ["AngsanaUPC"] = "AngsanaUPC",
        ["BrowalliaNew"] = "Browallia New",
        ["CordiaNew"] = "Cordia New",
    };

    /// <summary>
    /// Families whose PostScript names are the family name without spaces ("NotoSansGujarati", "LiberationSerif",
    /// "DejaVuSans"): split again before each capital ("Noto Sans Gujarati").
    /// </summary>
    private static readonly Regex SpacedFamily = new("^(Noto|Liberation|DejaVu)[A-Z]", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>Where a space goes in such a name: before a capital that follows a small letter or a digit, and between "UI" and a word.</summary>
    private static readonly Regex WordStart = new("(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private readonly string _path;
    private readonly string _mediaFolder;
    private readonly bool _textOnly;
    private readonly bool _ocrLayer;
    private readonly bool _layout;
    private byte[]? _pdfBytes;
    private int _pictures;

    private PdfDocumentReader(string path, string mediaFolder, bool textOnly, bool ocrLayer = false, bool layout = false)
    {
        _layout = layout && !textOnly;
        _path = path;
        _mediaFolder = mediaFolder;
        _textOnly = textOnly;
        _ocrLayer = ocrLayer;
    }

    /// <summary>Reads <paramref name="path"/> with pictures (extracted into <paramref name="mediaFolder"/>) and scans.</summary>
    public static HDocument Read(string path, string mediaFolder) => new PdfDocumentReader(path, mediaFolder, textOnly: false).ReadDocument();

    /// <summary>
    /// Like <see cref="Read"/>, for documents laid out like the PDF (DOCX, HWPX, ODT): blocks of text side by side
    /// become tables without borders, and the annotation layer (digital signatures, seals) floats in front of the text.
    /// </summary>
    public static HDocument ReadLayout(string path, string mediaFolder) =>
        new PdfDocumentReader(path, mediaFolder, textOnly: false, layout: true).ReadDocument();

    /// <summary>
    /// Like <see cref="Read"/>, but the invisible text of a scan (its OCR layer, PdfOptions.Ocr) is the page's text:
    /// the words become paragraphs and the scan under them is left out.
    /// </summary>
    /// <remarks>
    /// With <paramref name="layout"/> (documents: DOCX, ODT, HWPX) a recognized scan's tables, seals and signatures and its
    /// words' size and weight are read from its pixels as well (PdfDocumentReader.ScanLayout).
    /// </remarks>
    public static HDocument ReadWithOcrLayer(string path, string mediaFolder, bool layout = false) =>
        new PdfDocumentReader(path, mediaFolder, textOnly: false, ocrLayer: true, layout: layout).ReadDocument();

    /// <summary>
    /// Reads only the text, including invisible text (the OCR layer of scanned PDFs); pictures and scans are left out.
    /// </summary>
    public static HDocument ReadText(string path) => new PdfDocumentReader(path, "", textOnly: true).ReadDocument();

    // ───────────────────────── Model of a page ─────────────────────────

    /// <summary>
    /// A word with its box (points, y upwards from the bottom of the visible page) and formatting.
    /// <paramref name="DrawnForward"/>: its page draws right-to-left text left to right in reading order (PageWord).
    /// <paramref name="Glued"/>: no space stands before it (a footnote's mark).
    /// </summary>
    private sealed record TextWord(string Text, double Left, double Right, double Top, double Bottom, double Baseline, double Size, HCharFormat Format, string? Link,
        bool DrawnForward = false, bool Recognized = false, bool Glued = false);

    /// <summary>A text line (or the part of it in one column).</summary>
    private sealed class TextLine(List<TextWord> words, int row = 0)
    {
        public List<TextWord> Words { get; } = words;

        /// <summary>The row of the page the line is on: the parts of a line split at wide gaps share it.</summary>
        public int Row { get; } = row;

        /// <summary>Indexes of the words a tab leads to (the start of each part after the first of a tabbed row).</summary>
        public List<int> Tabs { get; } = [];

        private int? _leaderIndex;

        /// <summary>Index of the word holding the dot leader of a table-of-contents entry ("Title.....12"), -1 for other lines.</summary>
        public int LeaderIndex => _leaderIndex ??= FindLeader(Words);

        public double Left => Words[0].Left;
        public double Right => Words[^1].Right;
        public double Top => Words.Max(w => w.Top);
        public double Bottom => Words.Min(w => w.Bottom);
        public double Baseline => Words[0].Baseline;
        public double Size => Words.Max(w => w.Size);

        private double? _mainSize;

        /// <summary>
        /// Size of most of the line's characters (rounded to half points), like <see cref="Item.Size"/>: one larger word
        /// (an emphasised word or a name) does not change it, a line that is larger throughout does.
        /// </summary>
        public double MainSize => _mainSize ??= Words.GroupBy(w => Math.Round(w.Size * 2) / 2)
            .OrderByDescending(g => g.Sum(w => w.Text.Length)).ThenByDescending(g => g.Key).Select(g => g.Key).First();

        public string Text => string.Join(' ', Words.Select(w => w.Text));

        private bool? _rightToLeft;

        /// <summary>Mostly Arabic or Hebrew: read from right to left, so its first word is the rightmost one.</summary>
        public bool RightToLeft => _rightToLeft ??= ComplexScripts.Direction(string.Concat(Words.Select(w => w.Text))) < 0;

        /// <summary>The word the line starts with in reading order.</summary>
        public TextWord First => RightToLeft ? Words[^1] : Words[0];

        /// <summary>The word the line ends with in reading order.</summary>
        public TextWord Last => RightToLeft ? Words[0] : Words[^1];
    }

    /// <summary>A paragraph, a picture or a ruled table on a page, the unit of reading order.</summary>
    private sealed class Item
    {
        public List<TextLine> Lines { get; } = [];
        public string? PicturePath { get; init; }
        public PdfRectangle? PictureBounds { get; init; }
        public RuledTable? Table { get; init; }

        /// <summary>A short rule standing alone right under the paragraph's last line (under a motto or a title, PdfDocumentReader.Fit).</summary>
        public Rule? RuleBelow { get; set; }

        /// <summary>One of paragraphs stacked on a common centre in a cell of a table without rules (<see cref="MarkCentredStacks"/>).</summary>
        public bool Centred { get; set; }

        private PdfRectangle? Box => PictureBounds ?? Table?.Bounds;

        public double Left => Box?.Left ?? Lines.Min(l => l.Left);
        public double Right => Box?.Right ?? Lines.Max(l => l.Right);
        public double Top => Box?.Top ?? Lines[0].Top;
        public double Bottom => Box?.Bottom ?? Lines[^1].Bottom;
        public double Width => Right - Left;
        public bool IsPicture => PicturePath is not null;
        public bool IsTable => Table is not null;

        /// <summary>Size of most of the text (by characters).</summary>
        public double Size => Lines.SelectMany(l => l.Words).GroupBy(w => Math.Round(w.Size * 2) / 2)
            .OrderByDescending(g => g.Sum(w => w.Text.Length)).Select(g => g.Key).FirstOrDefault(10);

        public string Text => Table?.Text ?? string.Join(' ', Lines.Select(l => l.Text));

        /// <summary>A paragraph of mostly right-to-left lines.</summary>
        public bool RightToLeft => !IsPicture && !IsTable && Lines.Count(l => l.RightToLeft) * 2 > Lines.Count;

        /// <summary>A picture cut out of a scan (<see cref="ReadScan"/>): it keeps its place across the page.</summary>
        public bool IsMark { get; init; }

        /// <summary>Left and right edges of the column (or the text area) the item sits in, set by the reading order.</summary>
        public double ContainerLeft { get; set; }
        public double ContainerRight { get; set; }

        /// <summary>Right edge the page's justified paragraphs share (<see cref="MarkJustifyEdge"/>), when it has one.</summary>
        public double? JustifyRight { get; set; }

        /// <summary>Starts left of the text area of a scanned page (<see cref="MarkScanBody"/>): it keeps its place by a negative indent.</summary>
        public bool HangsOut { get; set; }

        /// <summary>A line starting where the page's paragraphs do with their first lines (<see cref="MarkIndents"/>): not a centred one.</summary>
        public bool SharesIndent { get; set; }
    }

    private sealed class PageContent(int index, double width, double height)
    {
        public int Index { get; } = index;
        public double Width { get; } = width;
        public double Height { get; } = height;
        public List<Item> Items { get; set; } = [];
        public bool Scanned { get; set; }
        public string? ScanPath { get; set; }

        /// <summary>A scanned page without print (<see cref="IsBlankScan"/>), left out of a recognized document.</summary>
        public bool Blank { get; set; }

        /// <summary>Left edge of the running text of a recognized scan (<see cref="MarkScanBody"/>), when the page has some.</summary>
        public double? BodyLeft { get; set; }

        /// <summary>Right edge of that running text.</summary>
        public double? BodyRight { get; set; }

        /// <summary>From the paper's top edge to the first text or picture of a recognized scan.</summary>
        public double? ScanTop { get; set; }

        /// <summary>Where the page's text area starts: what the indents of its blocks are measured from.</summary>
        public double TextLeft => BodyLeft ?? Items.Min(i => i.Left);

        /// <summary>The round black seals of a recognized scan (<see cref="ScanRules.BlackSeals"/>).</summary>
        public List<PdfRectangle> Seals { get; } = [];

        /// <summary>Pictures of the annotation layer, floating in front of the text (PdfDocumentReader.Annotations).</summary>
        public List<Overlay> Overlays { get; set; } = [];

        /// <summary>The footnotes at the foot of the page (<see cref="TakeFootnotes"/>).</summary>
        public List<Footnote> Notes { get; set; } = [];
    }

    // ───────────────────────── Document ─────────────────────────

    private HDocument ReadDocument()
    {
        PdfDocument pdf;
        try
        {
            pdf = PdfDocument.Open(_path, new ParsingOptions { UseLenientParsing = true, SkipMissingFonts = true });
        }
        catch (PdfDocumentEncryptedException)
        {
            throw PasswordProtected();
        }

        using (pdf)
        {
            _stamps = new PdfStampedText(pdf.Structure.TokenScanner);
            var pages = new List<PageContent>();
            try
            {
                // Recognized words (an OCR layer) get their marks put right from the whole document first.
                IEnumerable<Page> all = pdf.GetPages();
                if (_ocrLayer || _textOnly)
                {
                    all = all.ToList();
                    ReadRecognizedWords((List<Page>)all);
                }
                foreach (var page in all)
                    pages.Add(ReadPage(page));
            }
            catch (PdfDocumentEncryptedException)
            {
                throw PasswordProtected();
            }

            if (pages.Any(p => !p.Blank))
                pages.RemoveAll(p => p.Blank);
            var numbers = _layout && !_ocrLayer ? FindPageNumbers(pages) : null;
            RemoveRepeatedHeadersAndFooters(pages);
            var notes = NumberedThrough(pages) ? pages.SelectMany(p => p.Notes).ToDictionary(n => n.Number) : null;
            foreach (var page in pages.Where(p => !p.Scanned))
            {
                if (notes is null)
                    page.Items.AddRange(page.Notes.SelectMany(n => Paragraphs(Lines(n.Words))));
                page.Items = MarkIndents(MarkJustifyEdge(ReadingOrder(page.Items)));
                if (_layout && _ocrLayer)
                    MarkScanBody(page);
            }
            var title = NullIfBlank(pdf.Information.Title);
            var document = Build(pages, title, numbers);
            PlaceNotes(document, notes);
            return document;
        }
    }

    internal static InvalidOperationException PasswordProtected() =>
        new("The PDF is password-protected. Open it with its password and save a copy without one, then convert that copy.");

    /// <summary>
    /// The text of each page in <paramref name="pages"/> (zero-based), read like <see cref="ReadText"/> (reading order,
    /// invisible OCR text included) but page by page, with running heads and page numbers kept: "" for a page without
    /// text. Paragraphs are separated by an empty line, lines end with CR LF.
    /// </summary>
    public static IReadOnlyList<string> PageTexts(string path, IReadOnlyList<int> pages, CancellationToken cancellationToken = default)
    {
        var reader = new PdfDocumentReader(path, "", textOnly: true);
        try
        {
            using var pdf = PdfDocument.Open(path, new ParsingOptions { UseLenientParsing = true, SkipMissingFonts = true });
            var texts = new List<string>(pages.Count);
            foreach (var index in pages)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var page = reader.ReadPage(pdf.GetPage(index + 1));
                if (page.Scanned)
                {
                    texts.Add("");
                    continue;
                }
                page.Items = MarkIndents(MarkJustifyEdge(ReadingOrder(page.Items)));
                texts.Add(PlainText(reader.Build([page], null)).TrimEnd());
            }
            return texts;
        }
        catch (PdfDocumentEncryptedException)
        {
            throw PasswordProtected();
        }
    }

    private PageContent ReadPage(Page page)
    {
        // PdfPig gives every position (letters, lines, pictures, links) on the page as it is shown: turned by its
        // /Rotate and measured from the bottom-left corner of its visible part (the crop box). Page.Width and Height
        // are that part's size, width and height swapped on a page turned by 90°, as PDFium renders it.
        var content = new PageContent(page.Number - 1, page.Width, page.Height);

        var words = _readWords is not null && _readWords.Remove(page.Number, out var read) ? read : PageWords(page);

        if (words.Count == 0)
        {
            // A scan, a page of drawings, or a page whose text runs sideways as shown (a portrait page turned by
            // /Rotate): the rendered page keeps everything.
            content.Scanned = true;
            // An editable document made from a scan leaves out the blank back of a sheet (only print showing through).
            if (_layout && _ocrLayer && !_textOnly && IsBlankScan(page.Number - 1))
                content.Blank = true;
            else if (!_textOnly)
                content.ScanPath = RenderScan(page.Number - 1);
            return content;
        }

        // The number and the day stamped into a signed document are part of its text.
        var stamped = _ocrLayer ? [] : AddStamps(page, words);

        if (_layout && !_ocrLayer)
        {
            JoinRaisedMarks(words);
            content.Notes = TakeFootnotes(words);
        }

        // A recognized scan in a document: its tables' rules, its seals and signatures and its words' look come from its pixels.
        List<Rule>? scanRules = null;
        List<Item> marks = [], diagrams = [];
        if (_layout && _ocrLayer && words.Any(w => w.Recognized))
            (scanRules, marks, diagrams) = ReadScan(content, words);

        // Plain text (TXT, page texts for slides) keeps table cells as paragraphs in reading order.
        var tables = _textOnly ? [] : RuledTables(page.Paths, words, scanRules);
        var pictures = _textOnly ? [] : Pictures(page, content).Concat(marks).Concat(diagrams).ToList();
        // Documents (DOCX, HWPX, ODT): blocks of text side by side become tables without borders (found before tabbed
        // rows are joined: "Nơi nhận:" and the signer's title are two blocks, not a row with a tab), and the annotation
        // layer (signatures, seals, the stamped number of a signed document) floats in front of the text.
        // Short rules standing alone: under a motto, a body's name or a title (a paragraph's rule), or under words (underlined).
        var lone = _layout ? LoneRules(page.Paths, scanRules, tables, words) : [];
        if (_layout)
        {
            if (words.Count > 0)
            {
                var layoutTables = LayoutTables(Paragraphs(Lines(words)), pictures, content.Height);
                var taken = layoutTables.SelectMany(t => t.Cells).SelectMany(c => c.Words).ToHashSet();
                words.RemoveAll(taken.Contains);
                tables.AddRange(layoutTables);
            }
            content.Overlays = AnnotationOverlays(page, content, stamped);
        }
        content.Items = words.Count > 0 ? PartAtSeals(TextItems(words), content.Seals) : [];
        if (lone.Count > 0)
        {
            AttachRules(content.Items, lone);
            foreach (var table in tables)
                table.Separators.AddRange(lone.Where(r => table.Cells.Any(c => c.Words.Any(r.Row.Contains))));
        }
        content.Items.AddRange(tables.Select(t => new Item { Table = t }));
        // A picture in a table cell goes into that cell, the others stay pictures of the page.
        if (!_textOnly)
            content.Items.AddRange(PlacePictures(tables, pictures));
        FloatMarks(content, tables, marks);
        return content;
    }

    /// <summary>
    /// PdfPig's word extractor with its usual gap (a fifth of the wider of the letters, or of their size), measured with
    /// a letter's advance where its glyph box is a missing font's whole bounding box (see <see cref="HorizontalBox"/>):
    /// with that box a date and the signer's name in the next cell, 4 pt apart, made one word.
    /// </summary>
    private static readonly NearestNeighbourWordExtractor WordExtractor = new(new NearestNeighbourWordExtractor.NearestNeighbourWordExtractorOptions
    {
        MaximumDistance = (a, b) =>
        {
            var gap = 0.2 * Math.Max(Math.Max(LetterWidth(a), a.PointSize), Math.Max(LetterWidth(b), b.PointSize));
            return a.TextOrientation == TextOrientation.Other || b.TextOrientation == TextOrientation.Other ? 2 * gap : gap;
        },
    });

    /// <summary>A letter's glyph width, or its advance when the glyph box is far wider than the advance.</summary>
    private static double LetterWidth(Letter letter)
    {
        var advance = Math.Abs(letter.EndBaseLine.X - letter.StartBaseLine.X);
        var glyph = letter.BoundingBox.Width;
        return advance > 0 && glyph > 2 * advance + 0.5 * Math.Max(1, letter.PointSize) ? advance : glyph;
    }

    /// <summary>
    /// A word's box from where its letters are drawn. A font left out of the PDF (Office's "Times New Roman" without the
    /// file, as Excel and Word print it) has no glyph outlines here, and PdfPig gives every letter the font's whole
    /// bounding box: 33 pt wide for a 13 pt digit, so a word in a table cell reaches over the next column's rule. Such a
    /// letter takes its advance on the baseline instead, between the font's usual ascent and descent.
    /// </summary>
    private static PdfRectangle HorizontalBox(PdfRectangle box, IReadOnlyList<Letter> letters)
    {
        double? left = null, right = null, top = null, bottom = null;
        var bogus = false;
        foreach (var letter in letters)
        {
            if (string.IsNullOrWhiteSpace(letter.Value))
                continue;
            var glyph = letter.BoundingBox;
            var start = Math.Min(letter.StartBaseLine.X, letter.EndBaseLine.X);
            var end = Math.Max(letter.StartBaseLine.X, letter.EndBaseLine.X);
            var size = Math.Max(1, letter.PointSize);
            double l, r, tp, bt;
            if (LetterWidth(letter) != glyph.Width)
            {
                bogus = true;
                (l, r) = (start, end);
                (tp, bt) = (letter.StartBaseLine.Y + 0.75 * size, letter.StartBaseLine.Y - 0.22 * size);
            }
            else
            {
                (l, r, tp, bt) = (glyph.Left, glyph.Right, glyph.Top, glyph.Bottom);
            }
            left = Math.Min(left ?? l, l);
            right = Math.Max(right ?? r, r);
            top = Math.Max(top ?? tp, tp);
            bottom = Math.Min(bottom ?? bt, bt);
        }
        return bogus && left is { } a && right is { } b && top is { } c && bottom is { } d ? new PdfRectangle(a, d, b, c) : box;
    }

    /// <summary>Most a line of text may lean (degrees) and still be read as running left to right.</summary>
    private const double MaxTilt = 3;

    /// <summary>
    /// Text that runs left to right: level, or leaning a little. Tesseract writes each line of a scan at the angle the
    /// scan is turned by (0.3° on "2324_UBND-VP"), and PdfPig calls any angle but 0 "other": two thirds of that page's
    /// recognized words were left out, in the paragraphs and the table (TG6).
    /// </summary>
    private static bool Level(TextOrientation orientation, IReadOnlyList<Letter> letters) =>
        orientation == TextOrientation.Horizontal || orientation == TextOrientation.Other && letters.All(l => Tilt(l) <= MaxTilt);

    /// <summary>The angle (degrees) of a letter's baseline: 0 for level text, 90 and more for text that does not run to the right.</summary>
    private static double Tilt(Letter letter)
    {
        var dx = letter.EndBaseLine.X - letter.StartBaseLine.X;
        var dy = letter.EndBaseLine.Y - letter.StartBaseLine.Y;
        if (Math.Abs(dx) < 1e-6)
            return Math.Abs(dy) < 1e-6 ? 0 : 90;
        return Math.Abs(Math.Atan2(dy, dx)) * 180 / Math.PI;
    }

    /// <summary>
    /// The visible words of <paramref name="page"/> (and its invisible OCR words when the text is read or OCR was asked
    /// for), with their places and formatting. Words that do not run left to right on the page are left out; when
    /// <paramref name="skipped"/> is given, their boxes are added to it (the exact layout keeps them as pixels).
    /// </summary>
    private List<TextWord> PageWords(Page page, List<PdfRectangle>? skipped = null)
    {
        var links = page.GetHyperlinks()
            .Where(h => h.Uri is { } uri && (uri.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || uri.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || uri.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase)))
            .Select(h => (Bounds: Upright(h.Bounds), Uri: h.Uri!))
            .ToList();

        // Text that needs shaping (Arabic, Indic, ...) is read in content-stream order (PdfDocumentReader.ComplexText).
        var pageLetters = ContentLetters(page);
        IEnumerable<PageWord> pageWords;
        if (HasComplexText(pageLetters))
        {
            pageWords = ComplexWords(pageLetters);
        }
        else
        {
            var found = WordExtractor.GetWords(pageLetters.Where(l => l.Value.Length > 0).ToList())
                .Where(w => w.Letters.Count > 0).ToList();
            skipped?.AddRange(found.Where(w => !Level(w.TextOrientation, w.Letters)).Select(w => w.BoundingBox));
            pageWords = found.Where(w => Level(w.TextOrientation, w.Letters))
                .Select(w => new PageWord(w.Text, HorizontalBox(w.BoundingBox, w.Letters), w.Letters, w.Letters[0]));
        }

        var words = new List<TextWord>();
        foreach (var word in pageWords)
        {
            if (string.IsNullOrWhiteSpace(word.Text))
                continue;
            var letters = word.Letters.Where(l => !string.IsNullOrWhiteSpace(l.Value)).ToList();
            if (letters.Count == 0)
                continue;
            // Invisible text is the OCR layer of a scan: part of the text, not of the page's look (unless OCR was asked for).
            var invisible = letters.All(l => l.RenderingMode == TextRenderingMode.Neither);
            if (!_textOnly && !_ocrLayer && invisible)
                continue;
            var lead = string.IsNullOrWhiteSpace(word.Lead.Value) ? letters[0] : word.Lead;
            var box = word.Box;
            var size = Median(letters.Select(LetterSize));
            var center = new PdfPoint((box.Left + box.Right) / 2, (box.Top + box.Bottom) / 2);
            var link = links.FirstOrDefault(l => Inside(l.Bounds, center)).Uri;
            var format = Format(lead, size);
            // An OCR layer's font only places the words (Tesseract's GlyphLessFont): the document's own font is used.
            if (invisible)
                format = format with { Font = null, Bold = false, Italic = false };
            words.Add(new TextWord(CleanText(word.Text), box.Left, box.Right, box.Top, box.Bottom,
                lead.StartBaseLine.Y, Math.Max(1, size), format, link, word.DrawnForward, Recognized: invisible));
        }
        return words;
    }

    /// <summary>
    /// Words → lines → paragraphs, with tabbed rows joined. <paramref name="joinRows"/> (a cell of a table without
    /// rules): every row split at a gap is one line again, the gap kept as spaces ("Số:      /CAT-ANM", where the
    /// number of a signed document is stamped later).
    /// </summary>
    private static List<Item> TextItems(List<TextWord> words, bool joinRows = false)
    {
        var lines = Lines(words);
        if (joinRows)
            return Paragraphs(JoinRows(lines));
        var items = Paragraphs(lines);
        if (JoinTabbedRows(lines, items) is { } joined)
            items = Paragraphs(joined);
        return items;
    }

    /// <summary>
    /// The parts of each split row as one line, and every wide gap in a line (wider than an em: the blank left for a
    /// number or a day) kept as spaces about as wide.
    /// </summary>
    private static List<TextLine> JoinRows(List<TextLine> lines)
    {
        var result = new List<TextLine>();
        foreach (var row in lines.GroupBy(l => l.Row))
        {
            var ordered = row.SelectMany(l => l.Words).OrderBy(w => w.Left).ToList();
            var words = new List<TextWord> { ordered[0] };
            foreach (var word in ordered.Skip(1))
            {
                var gap = word.Left - words[^1].Right;
                var spaces = gap > word.Size ? (int)Math.Clamp(Math.Round(gap / (0.25 * word.Size)), 2, 60) : 1;
                words.Add(spaces > 1 ? word with { Text = new string(' ', spaces - 1) + word.Text } : word);
            }
            result.Add(new TextLine(words, row.Key));
        }
        return result;
    }

    /// <summary>
    /// The box from edge to edge of a rectangle that PdfPig may have turned: on a page with /Rotate 90 or 270 the
    /// corners of a field or a link keep the names they have in the file, and Left and Right are the same.
    /// </summary>
    private static PdfRectangle Upright(PdfRectangle box)
    {
        PdfPoint[] corners = [box.BottomLeft, box.BottomRight, box.TopLeft, box.TopRight];
        return new PdfRectangle(corners.Min(c => c.X), corners.Min(c => c.Y), corners.Max(c => c.X), corners.Max(c => c.Y));
    }

    private static bool Inside(PdfRectangle box, PdfPoint point) =>
        point.X >= box.Left && point.X <= box.Right && point.Y >= box.Bottom && point.Y <= box.Top;

    // ───────────────────────── Text formatting ─────────────────────────

    private static HCharFormat Format(Letter letter, double size)
    {
        var name = letter.FontName ?? letter.FontDetails?.Name ?? "";
        var bold = letter.FontDetails?.IsBold == true || letter.RenderingMode == TextRenderingMode.FillThenStroke
                   || Regex.IsMatch(name, "Bold|Black|Heavy|Semibold|SemiBold|Demi", RegexOptions.CultureInvariant);
        var italic = letter.FontDetails?.IsItalic == true || Regex.IsMatch(name, "Italic|Oblique", RegexOptions.CultureInvariant);
        return new HCharFormat(
            Bold: bold,
            Italic: italic,
            Size: (int)(Math.Round(size * 2) * 50),
            Font: FontFamily(name),
            Color: Color(letter.Color));
    }

    /// <summary>Style words at the end of a font name with spaces ("Times New Roman Bold Italic").</summary>
    private static readonly Regex TrailingStyle = new("(\\s+(Bold|Italic|Oblique|Regular|BoldItalic|BoldOblique))+$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    /// <summary>"ABCDEF+TimesNewRomanPS-BoldMT" → "Times New Roman"; null for names that are no family (F1, T3Font_0).</summary>
    internal static string? FontFamily(string postScriptName)
    {
        var name = SubsetPrefix.Replace(postScriptName, "");
        var cut = name.IndexOfAny(['-', ',']);
        if (cut > 0)
            name = name[..cut];
        // A name with spaces may carry its style too ("Times New Roman Bold,Bold", as some PDF makers write it): the family
        // is the name without it, or Word looks for a "Times New Roman Bold" font that no PC has (TG6).
        if (name.Contains(' ', StringComparison.Ordinal))
            name = TrailingStyle.Replace(name, "");
        foreach (var suffix in new[] { "PSMT", "MT", "PS" })
        {
            if (name.Length > suffix.Length + 2 && name.EndsWith(suffix, StringComparison.Ordinal))
            {
                if (KnownFonts.TryGetValue(name, out var mapped))
                    return mapped;
                name = name[..^suffix.Length];
            }
        }
        if (KnownFonts.TryGetValue(name, out var known))
            return known;
        if (SpacedFamily.IsMatch(name))
        {
            // "NotoSansCJKkr" → "Noto Sans CJK KR"
            var cjk = Regex.Match(name, "CJK(kr|jp|sc|tc|hk)$", RegexOptions.CultureInvariant);
            var spaced = WordStart.Replace(cjk.Success ? name[..cjk.Index] : name, " ").Replace("Deja Vu", "DejaVu", StringComparison.Ordinal);
            return cjk.Success ? $"{spaced} CJK {cjk.Groups[1].Value.ToUpperInvariant()}" : spaced;
        }
        return name.Length < 3 || Regex.IsMatch(name, "^(F|T3Font_?|Font)\\d+$", RegexOptions.CultureInvariant) ? null : name;
    }

    /// <summary>
    /// "#RRGGBB" of a text colour, black included: heading styles of the HWPX template are coloured, the PDF's text
    /// was not.
    /// </summary>
    private static string? Color(IColor? color)
    {
        if (color is null)
            return null;
        try
        {
            var (r, g, b) = color.ToRGBValues();
            return $"#{Channel(r):X2}{Channel(g):X2}{Channel(b):X2}";
        }
        catch (Exception ex) when (ex is InvalidOperationException or NotSupportedException or ArgumentException or IndexOutOfRangeException)
        {
            return null; // pattern and other colours without an RGB value
        }

        static int Channel(double value) => (int)Math.Round(Math.Clamp(value, 0, 1) * 255);
    }

    /// <summary>
    /// Latin ligatures (ﬁ, ﬂ, ...) and the presentation forms of Arabic and Hebrew (a font's positional shapes and
    /// ligatures such as ﻻ, which some PDFs map their glyphs to) as letters, so the text can be searched and edited.
    /// </summary>
    private static string CleanText(string text)
    {
        if (!text.Any(IsPresentationForm))
            return text;
        var sb = new StringBuilder(text.Length + 4);
        foreach (var ch in text)
            // A spacing form of a vowel sign (ﹰ) comes back with a space in front of the sign.
            sb.Append(IsPresentationForm(ch) ? ch.ToString().Normalize(NormalizationForm.FormKC).TrimStart(' ') : ch.ToString());
        return sb.ToString();
    }

    /// <summary>The blocks of Alphabetic and Arabic Presentation Forms, without the noncharacters in them.</summary>
    private static bool IsPresentationForm(char ch) => ch is >= 'ﬀ' and <= 'ﬆ' or >= 'יִ' and <= '﷏' or >= 'ﷰ' and <= '﷿' or >= 'ﹰ' and <= 'ﻼ';

    // ───────────────────────── Pictures ─────────────────────────

    /// <summary>Pictures of a text page. A picture covering the page behind text is the scan under an OCR layer: skipped.</summary>
    private IEnumerable<Item> Pictures(Page page, PageContent content)
    {
        var result = new List<Item>();
        SKBitmap? rendered = null;
        try
        {
            foreach (var image in page.GetImages().Take(200))
            {
                var box = image.BoundingBox;
                // A picture lying on its side: its file is not as the page shows it.
                var turned = Math.Abs(box.TopRight.X - box.TopLeft.X) < 0.01 * Math.Abs(box.TopRight.Y - box.TopLeft.Y);
                if (turned)
                    box = Upright(box);
                var bounds = new PdfRectangle(Math.Max(0, box.Left), Math.Max(0, box.Bottom), Math.Min(content.Width, box.Right), Math.Min(content.Height, box.Top));
                if (bounds.Width < 6 || bounds.Height < 6 || image.IsImageMask)
                    continue;
                if (bounds.Width * bounds.Height > 0.85 * content.Width * content.Height)
                    continue;

                string? path = null;
                if (!turned && IsPlainJpeg(image))
                {
                    path = NewMediaPath("jpg");
                    File.WriteAllBytes(path, image.RawMemory.ToArray());
                }
                else if (!turned && image.TryGetPng(out var png))
                {
                    path = NewMediaPath("png");
                    File.WriteAllBytes(path, png);
                }
                else
                {
                    // JPEG 2000, CCITT, unusual colour spaces ...: cut the picture out of the rendered page.
                    rendered ??= Render(content.Index);
                    path = Crop(rendered, bounds, content);
                }
                if (path is not null)
                    result.Add(new Item { PicturePath = path, PictureBounds = bounds });
            }
        }
        finally
        {
            rendered?.Dispose();
        }
        return result;
    }

    /// <summary>A DCT (JPEG) stream in grey or RGB without a decode array: the bytes are a JPEG file as they are.</summary>
    private static bool IsPlainJpeg(IPdfImage image)
    {
        var dictionary = image.ImageDictionary;
        if (!dictionary.TryGet(NameToken.Filter, out var filter))
            return false;
        var name = filter switch
        {
            NameToken single => single.Data,
            ArrayToken { Data.Count: 1 } array when array.Data[0] is NameToken only => only.Data,
            _ => null,
        };
        if (name is not ("DCTDecode" or "DCT") || dictionary.ContainsKey(NameToken.Decode))
            return false;
        var components = image.ColorSpaceDetails?.NumberOfColorComponents ?? 3;
        return components is 1 or 3;
    }

    private string NewMediaPath(string extension)
    {
        Directory.CreateDirectory(_mediaFolder);
        return Path.Combine(_mediaFolder, $"pdf-{++_pictures}.{extension}");
    }

    private SKBitmap Render(int pageIndex) => Render(pageIndex, annotations: true);

    /// <summary>The whole page as a JPEG, the format of scans.</summary>
    private string RenderScan(int pageIndex)
    {
        using var bitmap = Render(pageIndex);
        var path = NewMediaPath("jpg");
        using var data = bitmap.Encode(SKEncodedImageFormat.Jpeg, 85);
        File.WriteAllBytes(path, data.ToArray());
        return path;
    }

    private string? Crop(SKBitmap page, PdfRectangle bounds, PageContent content)
    {
        var scaleX = page.Width / content.Width;
        var scaleY = page.Height / content.Height;
        var rect = SKRectI.Round(new SKRect(
            (float)(bounds.Left * scaleX), (float)((content.Height - bounds.Top) * scaleY),
            (float)(bounds.Right * scaleX), (float)((content.Height - bounds.Bottom) * scaleY)));
        rect.Intersect(new SKRectI(0, 0, page.Width, page.Height));
        if (rect.Width < 2 || rect.Height < 2)
            return null;
        using var part = new SKBitmap();
        if (!page.ExtractSubset(part, rect))
            return null;
        var path = NewMediaPath("png");
        using var image = SKImage.FromBitmap(part);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(path, data.ToArray());
        return path;
    }

    // ───────────────────────── Headers and footers ─────────────────────────

    private static readonly Regex PageNumber = new(
        "^[\\s\\-–—(\\[]*(page|p\\.|페이지|第)?\\s*\\d+\\s*(/|of|페이지|쪽|页)?\\s*\\d*[\\s\\-–—)\\]]*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    /// <summary>Page numbers in roman numerals ("iv", "- XII -"), as front matter is often numbered.</summary>
    private static readonly Regex RomanPageNumber = new(
        "^[\\s\\-–—(\\[]*(?=[ivxlcdm])m{0,3}(cm|cd|d?c{0,3})(xc|xl|l?x{0,3})(ix|iv|v?i{0,3})[\\s\\-–—)\\]]*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    /// <summary>
    /// Leaves out what sits at the top or bottom edge of the pages only because it is a page (running heads, footers,
    /// page numbers), so text exports read on without it:
    /// <list type="bullet">
    /// <item>paragraphs that repeat on most pages (digits are ignored, so "Page 3" matches "Page 4");</item>
    /// <item>running heads that change with the chapter: the same text at the same height on three pages or more,
    /// no larger than the body text (a heading that starts several pages is larger, and stays);</item>
    /// <item>bare page numbers ("12", "- 12 -", "Page 3 of 10", "iv");</item>
    /// <item>the same picture (a logo) at the same place on most pages.</item>
    /// </list>
    /// </summary>
    private static void RemoveRepeatedHeadersAndFooters(List<PageContent> pages)
    {
        var textPages = pages.Where(p => !p.Scanned).ToList();
        if (textPages.Count < 2)
            return;
        bool AtEdge(Item item, PageContent page) => item.Top > page.Height * 0.9 || item.Bottom < page.Height * 0.1;
        static string Key(Item item) => Regex.Replace(item.Text, "\\d+", "#").Trim();
        static (string Key, long Top) Place(Item item) => (Key(item), (long)Math.Round(item.Top / 2));

        var edgeText = textPages.SelectMany(p => p.Items.Where(i => !i.IsPicture && AtEdge(i, p)).Select(i => (Page: p.Index, Item: i))).ToList();
        var counts = edgeText.Select(x => (x.Page, Key: Key(x.Item))).Distinct()
            .GroupBy(x => x.Key)
            .ToDictionary(g => g.Key, g => g.Count());
        var placeCounts = edgeText.Select(x => (x.Page, Place: Place(x.Item))).Distinct()
            .GroupBy(x => x.Place)
            .ToDictionary(g => g.Key, g => g.Count());
        var bodySize = BodySize([.. textPages.SelectMany(p => p.Items.Where(i => !i.IsPicture))]);
        var needed = Math.Max(2, (int)Math.Ceiling(textPages.Count * 0.5));

        bool RunningText(Item item) =>
            item.Lines.Count <= 2
            && (counts.GetValueOrDefault(Key(item)) >= needed
                || (placeCounts.GetValueOrDefault(Place(item)) >= 3 && item.Size <= bodySize + 0.5)
                || PageNumber.IsMatch(item.Text) || RomanPageNumber.IsMatch(item.Text));

        var pictureKeys = textPages.SelectMany(p => p.Items.Where(i => i.IsPicture && AtEdge(i, p))).ToDictionary(i => i, PictureKey);
        var pictureCounts = textPages
            .SelectMany(p => p.Items.Where(pictureKeys.ContainsKey).Select(i => (Page: p.Index, Key: pictureKeys[i])).Distinct())
            .GroupBy(x => x.Key)
            .ToDictionary(g => g.Key, g => g.Count());

        foreach (var page in textPages)
        {
            page.Items.RemoveAll(i => AtEdge(i, page) && (i.IsPicture
                ? pictureCounts.GetValueOrDefault(pictureKeys[i]) >= needed
                : RunningText(i)));
        }
    }

    /// <summary>A picture's place (to 2 points) and content: the same logo on every page has the same key.</summary>
    private static string PictureKey(Item item)
    {
        var bounds = item.PictureBounds!.Value;
        var bytes = File.ReadAllBytes(item.PicturePath!);
        return FormattableString.Invariant($"{Math.Round(bounds.Left / 2)},{Math.Round(bounds.Top / 2)},{Math.Round(bounds.Width / 2)},{Math.Round(bounds.Height / 2)}:")
               + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes));
    }

    // ───────────────────────── Building the document ─────────────────────────

    private HDocument Build(List<PageContent> pages, string? title, PageNumbers? numbers = null)
    {
        var document = new HDocument { Title = title };
        var items = pages.SelectMany(p => p.Items.Where(i => !i.IsPicture && !i.IsTable)).ToList();
        var bodySize = BodySize(items);
        var headingLevels = HeadingLevels(items, bodySize);
        var lineRatio = TypicalLineRatio(items);
        var (left, right, top, bottom) = Margins(pages, lineRatio);
        if (_layout && !_ocrLayer)
            document.KeepsSpaces = _fonts.KeepsSpaces = KeepsSpaces(items, _fonts);

        HSection? section = null;
        foreach (var page in pages)
        {
            // A scan's page that starts above the others (a digital signature's lines over the first page's head) has a
            // margin of its own: it would move the text of every page up to the paper's edge.
            var pageTop = page.ScanTop is { } scanTop && scanTop < top - 2 ? Math.Max(MinMargin, scanTop) : top;
            // A full page with tables starts higher by what it is likely to grow, or its last lines go to a page of their own.
            if (page.ScanTop is not null && page.Items.Any(i => i.IsTable))
            {
                var height = page.Items.Max(i => i.Top) - page.Items.Min(i => i.Bottom);
                var tables = page.Items.Where(i => i.IsTable).Sum(i => i.Top - i.Bottom);
                pageTop = Math.Clamp(page.Height - bottom - height - Math.Min(height * PageGrowth, tables * TableGrowth), MinMargin, pageTop);
            }
            var hpage = new HPage(Hwp(page.Width), Hwp(page.Height), Hwp(left), Hwp(right), Hwp(pageTop), Hwp(bottom), 0, 0, 0);
            // A first page without the number may have text where the others have it: it is a section of its own then.
            var numbered = numbers is not null && !(document.Sections.Count == 0 && ReachesNumberLine(page, numbers, lineRatio));
            if (numbered)
                hpage = WithNumberLine(hpage, numbers!);
            var newSection = section is null || section.Page != hpage;
            if (newSection)
            {
                section = new HSection { Page = hpage };
                document.Sections.Add(section);
                if (numbered)
                    AddPageNumbers(section, numbers!, document.Sections.Count == 1);
            }
            var blocks = section!.Blocks;
            var first = blocks.Count;

            if (page.Scanned)
            {
                if (page.ScanPath is { } scan)
                {
                    // Floating behind the (empty) paragraph at the paper's corner: the page image never pushes text.
                    var picture = new HImage(scan)
                    {
                        Width = hpage.Width,
                        Height = hpage.Height,
                        Anchor = new HAnchor("PAPER", "LEFT", 0, "PAPER", "TOP", 0, "BEHIND_TEXT", AllowOverlap: true),
                    };
                    var paragraph = new HParagraph { MarkFormat = new HCharFormat(Size: 100) };
                    paragraph.Inlines.Add(picture);
                    blocks.Add(paragraph);
                }
                else
                {
                    blocks.Add(new HParagraph());
                }
            }
            else
            {
                Item? previous = null;
                for (var i = 0; i < page.Items.Count; i++)
                {
                    var item = page.Items[i];
                    if (item.IsTable)
                        SpaceAboveTable(blocks, first, item, previous, lineRatio);
                    var row = new List<Item> { item };
                    while (_layout && item is { IsPicture: true, IsMark: false } && i + 1 < page.Items.Count
                           && page.Items[i + 1] is { IsPicture: true, IsMark: false } next && SideBySide(item, next))
                    {
                        row.Add(next);
                        i++;
                    }
                    var block = item.IsPicture ? PictureParagraph(row, previous, page.Width - left - right)
                        : item.IsTable ? TableBlock(item, lineRatio, _fonts)
                        : (HBlock)TextParagraph(item, previous, headingLevels, lineRatio, _fonts);
                    if (block is HParagraph justified)
                    {
                        KeepJustifiedWidth(justified, item, page.Width - right);
                        if (_layout && _ocrLayer)
                            KeepScanWidth(justified, item, page.Width - right, page.BodyRight);
                    }
                    AddAfterRule(blocks, block, previous);
                    if (item.RuleBelow is { } rule)
                        blocks.Add(RuleParagraph(item, rule));
                    previous = item;
                }
                if (page.Items.Count > 0)
                    ShiftRight(blocks, first, page.TextLeft - left, outward: _layout && _ocrLayer);
                if (blocks.Count == first)
                    blocks.Add(new HParagraph());
            }

            // The annotation layer floats in front of the text at its place on the paper, held by the page's first paragraph.
            if (!page.Scanned && page.Overlays.Count > 0)
            {
                if (blocks[first] is not HParagraph)
                    blocks.Insert(first, new HParagraph { MarkFormat = new HCharFormat(Size: 100) });
                var holder = (HParagraph)blocks[first];
                var raised = Math.Max(0, (page.ScanTop ?? 0) - pageTop);
                foreach (var overlay in page.Overlays)
                {
                    var fromTop = page.Height - overlay.Bounds.Top;
                    // The page grows back what it was raised by towards its foot.
                    if (overlay.WithText && pageTop < top)
                        fromTop = Math.Max(0, fromTop - raised * (1 - Math.Clamp(fromTop / page.Height, 0, 1)));
                    holder.Inlines.Add(new HImage(overlay.Path)
                    {
                        Width = Hwp(overlay.Bounds.Width),
                        Height = Hwp(overlay.Bounds.Height),
                        Anchor = new HAnchor("PAPER", "LEFT", Hwp(overlay.Bounds.Left), "PAPER", "TOP", Hwp(fromTop),
                            "IN_FRONT_OF_TEXT", AllowOverlap: true),
                    });
                }
            }

            // A table cannot start a page in every format: a tiny empty paragraph before it carries the page break.
            var lower = page.ScanTop - pageTop is { } points and > TopSpread && pageTop == top ? Hwp(points) : 0;
            if (_layout && !_ocrLayer && page.Items.Count > 0 && page.Height - BoxTop(page.Items[0], lineRatio) - pageTop is var down and > 1.5)
                lower = Hwp(down);
            // Word leaves out the space above a paragraph that starts a page by a page break: an empty line as high keeps it.
            if (_layout && !_ocrLayer && !newSection && lower > 0)
            {
                blocks.Insert(first, new HParagraph
                {
                    Format = new HParaFormat(Before: 0, After: 0, LineSpacing: new HLineSpacing(HLineSpacingKind.Fixed, lower)),
                    MarkFormat = new HCharFormat(Size: 100),
                });
                lower = 0;
            }
            if ((!newSection || lower > 0) && blocks[first] is HTable)
                blocks.Insert(first, new HParagraph { MarkFormat = new HCharFormat(Size: 100) });
            if (!newSection && blocks[first] is HParagraph startOfPage)
                startOfPage.PageBreakBefore = true;
            // A scan's page that starts lower (a chapter, the last lines) keeps its place.
            if (lower > 0 && blocks[first] is HParagraph lowered)
                lowered.Format = lowered.Format with { Before = (lowered.Format.Before ?? 0) + lower };
        }
        if (document.Sections.Count == 0)
        {
            var empty = new HSection();
            empty.Blocks.Add(new HParagraph());
            document.Sections.Add(empty);
        }
        return document;
    }

    /// <summary>Smallest margin (points): what printers reach.</summary>
    private const double MinMargin = 18;

    /// <summary>The first lines of a scan's pages lie this far apart (points) by the way the sheets went in.</summary>
    private const double TopSpread = 12;

    /// <summary>How much taller Word sets a scanned page of tables: rows of recognized cells take a line more here and there.</summary>
    private const double PageGrowth = 0.2;

    /// <summary>
    /// The most a page grows for the height of its tables. The heading's small one alone moved a full first page up to the
    /// paper's edge, into its digital signature; forms that are a third tables needed all of <see cref="PageGrowth"/>.
    /// </summary>
    private const double TableGrowth = 0.5;

    /// <summary>Largest top margin (points) of a recognized scan: a page that starts lower is a short or a chapter's page.</summary>
    private const double MaxTop = 90;

    /// <summary>Most a page's text is moved to its place right of the shared margin, points (more is a page of its own kind).</summary>
    private const double MaxShift = 36;

    /// <summary>
    /// Indents are measured from the left edge of the page's own text, the margin is the smallest of all pages: where a
    /// page starts further right (a list on another page hangs out to the left), its blocks are indented by the difference,
    /// or every line would sit too far left, be longer than in the PDF and break elsewhere. A recognized scan's margin is
    /// that of its running text (<see cref="Margins"/>): a page that starts further left moves out into it
    /// (<paramref name="outward"/>).
    /// </summary>
    private static void ShiftRight(List<HBlock> blocks, int first, double points, bool outward)
    {
        if (points > MaxShift || (outward ? Math.Abs(points) <= 2 : points <= 2))
            return;
        var shift = Hwp(points);
        foreach (var block in blocks.Skip(first))
        {
            if (block is HTable { Align: not HAlign.Center } table)
                table.Indent += shift;
            else if (block is HParagraph { Format.RightToLeft: not true } paragraph)
                paragraph.Format = paragraph.Format with
                {
                    Left = (paragraph.Format.Left ?? 0) + shift,
                    Tabs = paragraph.Format.Tabs?.Select(t => t with { Position = t.Position + shift }).ToList(),
                };
        }
    }

    /// <summary>
    /// The right margin is the smallest of all pages: where the justified text of a page ends further left, its paragraphs
    /// are indented on the right by the difference, or every line has room for more than in the PDF and breaks elsewhere.
    /// Word's sizes are half points: text set at 14.5 pt for the PDF's 14.3 is wider by as much, and so is its column.
    /// </summary>
    private static void KeepJustifiedWidth(HParagraph paragraph, Item item, double marginRight)
    {
        if (paragraph.Format is not { Align: HAlign.Justify, RightToLeft: not true } || item.JustifyRight is not { } edge
            || item.Lines.Take(item.Lines.Count - 1).Any(l => Math.Abs(l.Right - edge) >= 2.5))
            return;
        var scales = item.Lines.SelectMany(l => l.Words).Where(w => w.Size > 0).Select(w => Math.Round(w.Size * 2) / 2 / w.Size).ToList();
        var left = item.Lines.Skip(1).Min(l => l.Left);
        // Half a point of room: the PDF's positions are rounded, a full line must not lose its last word.
        var points = marginRight - (left + (edge - left) * Median(scales) + 0.5);
        if (points is > 0.5 and <= MaxShift)
            paragraph.Format = paragraph.Format with { Right = Hwp(points) };
    }

    /// <summary>
    /// The right margin of a recognized scan is that of its running text (<see cref="Margins"/>). Text that reaches over
    /// it keeps its line by a negative indent, and the paragraphs of a page whose text ends further left are indented by
    /// the difference: the lines of a tilted sheet don't share an edge for <see cref="KeepJustifiedWidth"/>.
    /// </summary>
    private static void KeepScanWidth(HParagraph paragraph, Item item, double marginRight, double? bodyRight)
    {
        if (item.IsPicture || paragraph.Format is { Align: HAlign.Center } or { RightToLeft: true } or { Right: not null })
            return;
        var over = item.Right - marginRight;
        if (over > 2)
            paragraph.Format = paragraph.Format with { Right = Hwp(-over) };
        else if (item.Lines.Count >= 2 && marginRight - bodyRight is { } narrower and > 2 and <= MaxShift && item.Right <= bodyRight + 2)
            paragraph.Format = paragraph.Format with { Right = Hwp(narrower) };
    }

    private static int Hwp(double points) => (int)Math.Round(points * Unit);

    /// <summary>The size of most body text (by characters, rounded to half points).</summary>
    private static double BodySize(List<Item> items) =>
        items.SelectMany(i => i.Lines).SelectMany(l => l.Words).GroupBy(w => Math.Round(w.Size * 2) / 2)
            .OrderByDescending(g => g.Sum(w => w.Text.Length)).Select(g => g.Key).FirstOrDefault(10);

    /// <summary>Heading level by size: short paragraphs clearly larger than the body text, the largest size first.</summary>
    private static Dictionary<double, int> HeadingLevels(List<Item> items, double bodySize)
    {
        var sizes = items.Where(i => IsHeadingCandidate(i, bodySize)).Select(i => Math.Round(i.Size)).Distinct().OrderByDescending(s => s).ToList();
        var levels = new Dictionary<double, int>();
        for (var i = 0; i < sizes.Count; i++)
            levels[sizes[i]] = Math.Min(6, i + 1);
        return levels;
    }

    private static bool IsHeadingCandidate(Item item, double bodySize) =>
        !item.IsPicture && item.Lines.Count <= 3 && item.Text.Length <= 200 && item.Size >= bodySize * 1.15 && item.Size >= bodySize + 1
        && !item.Lines.Any(l => l.LeaderIndex >= 0); // a table-of-contents entry is no heading

    /// <summary>
    /// Margins shared by the text pages: the smallest distances from the paper edges to any text or picture. At the sides
    /// of a recognized scan only its running text counts (<see cref="MarkScanBody"/>), without a page set far from the others;
    /// at its top a page that starts well above the others doesn't count (it gets a margin of its own).
    /// </summary>
    private static (double Left, double Right, double Top, double Bottom) Margins(List<PageContent> pages, double lineRatio)
    {
        const double Min = MinMargin, Max = 108, Default = 72;
        double? left = null, right = null, top = null, bottom = null;
        foreach (var page in pages.Where(p => !p.Scanned && p.Items.Count > 0))
        {
            left = Math.Min(left ?? double.MaxValue, page.Items.Min(i => i.Left));
            right = Math.Min(right ?? double.MaxValue, page.Width - page.Items.Max(i => i.Right));
            top = Math.Min(top ?? double.MaxValue, page.Height - page.Items.Max(i => IsRecognized(i) ? i.Top : BoxTop(i, lineRatio)));
            bottom = Math.Min(bottom ?? double.MaxValue, page.Items.Min(i => i.Bottom));
        }
        var text = pages.Where(p => !p.Scanned && p.Items.Count > 0).ToList();
        left = Usual(text.Select(p => p.BodyLeft)) ?? left;
        right = Usual(text.Select(p => p.Width - p.BodyRight)) ?? right;
        top = Usual(text.Select(p => p.ScanTop is { } start ? Math.Min(start, MaxTop) : (double?)null), TopSpread) ?? top;
        static double? Usual(IEnumerable<double?> edges, double spread = MaxShift)
        {
            var bodies = edges.OfType<double>().ToList();
            if (bodies.Count == 0)
                return null;
            var usual = Median(bodies);
            return bodies.Where(b => b >= usual - spread).Min();
        }
        static double Clamp(double? value) => Math.Clamp(value ?? Default, Min, Max);
        // Word and 한글 set lines and table rows a little taller than the PDF did: a full page keeps a line of room at
        // the bottom, two for a paragraph that breaks elsewhere (each page starts with a page break, so the room never
        // pulls the next page's text up).
        const double Room = 30;
        var slack = bottom is { } b ? Math.Min(Room, Math.Max(0, b - Min)) : 0;
        return (Clamp(left), Clamp(right), Clamp(top), Clamp(bottom - slack));
    }

    /// <summary>Distance between baselines relative to the font size in multi-line paragraphs (1.2 when unknown).</summary>
    private static double TypicalLineRatio(List<Item> items)
    {
        var ratios = items.Where(i => i.Lines.Count >= 2).Select(i => Pitch(i) / i.Size).Where(r => r is > 0.8 and < 3).ToList();
        return ratios.Count == 0 ? 1.2 : Median(ratios);
    }

    private static double Pitch(Item item)
    {
        var gaps = new List<double>();
        for (var i = 1; i < item.Lines.Count; i++)
            gaps.Add(item.Lines[i - 1].Baseline - item.Lines[i].Baseline);
        return gaps.Count == 0 ? item.Size * 1.2 : Median(gaps);
    }

    /// <summary>
    /// A paragraph with pictures side by side (one on the page, more in a table cell), shrunk together to fit in
    /// <paramref name="maxWidth"/> points (a cell's inner width).
    /// </summary>
    private static HParagraph PictureParagraph(List<Item> pictures, Item? previous, double maxWidth)
    {
        const double Gap = 4; // points between pictures side by side (the space written between them)
        var (left, right) = (pictures.Min(p => p.Left), pictures.Max(p => p.Right));
        var first = pictures[0];
        var paragraph = new HParagraph();
        var containerCenter = (first.ContainerLeft + first.ContainerRight) / 2;
        var centered = Math.Abs((left + right) / 2 - containerCenter) < Math.Max(6, (first.ContainerRight - first.ContainerLeft) * 0.05)
                       && right - left < (first.ContainerRight - first.ContainerLeft) * 0.9;
        paragraph.Format = new HParaFormat(Align: centered ? HAlign.Center : HAlign.Left, Before: SpaceBefore(pictures.MaxBy(p => p.Top)!, previous), After: 0,
            // Word's single line spacing (130 % in the model): a smaller multiple would cut off the top of the picture.
            LineSpacing: new HLineSpacing(HLineSpacingKind.Percent, 130));
        // A stamp in the margin of a scan stays there, and an emblem over the name of the body it stands for.
        if (!centered && (first.HangsOut || first.IsMark || maxWidth >= 100 && left - first.ContainerLeft > 2))
            paragraph.Format = paragraph.Format with { Left = Hwp(left - first.ContainerLeft) };
        var widths = pictures.Sum(p => p.Width);
        var scale = Math.Min(1, Math.Max(6, maxWidth - Gap * (pictures.Count - 1)) / widths);
        foreach (var picture in pictures)
        {
            if (paragraph.Inlines.Count > 0)
                paragraph.Inlines.Add(new HText(" ", default));
            var bounds = picture.PictureBounds!.Value;
            paragraph.Inlines.Add(new HImage(picture.PicturePath!) { Width = Hwp(bounds.Width * scale), Height = Hwp(bounds.Height * scale) });
        }
        return paragraph;
    }

    /// <param name="looseCell">
    /// In a cell of a table without rules, whose edges are only estimated: lines of different widths sharing their
    /// middle are centred even when the widest one touches the cell's edge.
    /// </param>
    /// <param name="fonts">Measures the text in the fonts Word will use, to keep a condensed paragraph's lines (<see cref="Condensed"/>).</param>
    private static HParagraph TextParagraph(Item item, Item? previous, Dictionary<double, int> headingLevels, double lineRatio, ExactFonts? fonts,
        bool looseCell = false)
    {
        var size = item.Size;
        var paragraph = new HParagraph();
        var rightToLeft = item.RightToLeft;
        // A table-of-contents entry: title, dot leader and page number on one line. It becomes a left-aligned paragraph
        // (indented like the PDF's level) with a right tab with dot leader at the right edge of the text.
        var entry = !rightToLeft && item.Lines.Count == 1 && item.Lines[0].LeaderIndex >= 0;
        if (!entry && headingLevels.TryGetValue(Math.Round(size), out var level) && item.Lines.Count <= 3 && item.Text.Length <= 200)
            paragraph.HeadingLevel = level;

        // Alignment and indents relative to the column (or text area) the paragraph is in. A right-to-left paragraph
        // starts at the right: its alignment and indents are measured from that side (HParaFormat.RightToLeft).
        var containerWidth = Math.Max(1, item.ContainerRight - item.ContainerLeft);
        var lefts = item.Lines.Select(l => l.Left - item.ContainerLeft).ToList();
        var rights = item.Lines.Select(l => item.ContainerRight - l.Right).ToList();
        var (starts, ends) = rightToLeft ? (rights, lefts) : (lefts, rights);
        var tolerance = Math.Max(3, containerWidth * 0.03);
        HAlign align;
        if (entry || item.SharesIndent)
            align = HAlign.Left;
        else if (item.Lines.All(l => Math.Abs((l.Left - item.ContainerLeft) - (item.ContainerRight - l.Right)) < tolerance) && (lefts.Min() > containerWidth * 0.04 || !item.Lines[0].First.Recognized && item.Lines.Count >= 2 && CentredLines(item)))
            align = HAlign.Center;
        else if (looseCell && (item.Centred || CentredLines(item)))
            align = HAlign.Center;
        else if (ends.All(r => r < 3) && starts.Min() > containerWidth * 0.15)
            align = HAlign.Right;
        else if (item.Lines.Count >= 2 && item.Width > containerWidth * 0.5 && (ends.Take(ends.Count - 1).All(r => r < 2.5)
                 || (!rightToLeft && item.JustifyRight is { } edge && item.Lines.Take(item.Lines.Count - 1).All(l => Math.Abs(l.Right - edge) < 2.5))))
            align = HAlign.Justify;
        else
            align = HAlign.Left;

        var recognized = IsRecognized(item);
        int? start = null, firstLine = null;
        if (align is HAlign.Left or HAlign.Justify)
        {
            var body = item.Lines.Count > 1 ? starts.Skip(1).Min() : starts[0];
            if (!item.HangsOut)
                body = Math.Max(0, body);
            if (Math.Abs(body) > 2)
                start = Hwp(body);
            var first = starts[0] - body;
            if (Math.Abs(first) > 2)
                firstLine = Hwp(first);
        }

        // The edges of a cell without rules are estimates: a centred line keeps its own middle.
        int? end = null;
        if (looseCell && align == HAlign.Center && !recognized && (item.Left + item.Right - item.ContainerLeft - item.ContainerRight) is var aside
            && Math.Abs(aside) > 2 && containerWidth - Math.Abs(aside) >= 1.03 * item.Width)
            (start, end) = aside > 0 ? ((int?)Hwp(aside), (int?)null) : (null, Hwp(-aside));

        // A tabbed row: a left tab stop where each part starts in the PDF.
        var tabs = rightToLeft ? [] : item.Lines.SelectMany(l => l.Tabs.Select(t => Hwp(l.Words[t].Left - item.ContainerLeft))).Distinct().Order()
            .Select(position => new HTabStop(position, HTabKind.Left, "NONE")).ToList();
        if (entry)
        {
            tabs.Add(new HTabStop(Hwp(item.Right - item.ContainerLeft), HTabKind.Right, "DOT"));
            tabs = [.. tabs.OrderBy(t => t.Position)];
        }

        var pitch = item.Lines.Count >= 2 ? Pitch(item) : size * lineRatio;
        var (height, exact) = LineHeightOf(item, previous, lineRatio);
        paragraph.Format = new HParaFormat(
            Align: align,
            Left: start,
            Right: end,
            FirstLine: firstLine,
            Tabs: tabs.Count > 0 ? tabs : null,
            Before: SpaceBefore(item, previous, lineRatio),
            After: 0,
            LineSpacing: !recognized ? new HLineSpacing(exact ? HLineSpacingKind.Fixed : HLineSpacingKind.AtLeast, Hwp(height))
                : FixedPitch(item, pitch, size) is { } fixedPitch ? new HLineSpacing(HLineSpacingKind.Fixed, Hwp(fixedPitch))
                // "At least" the PDF's line distance: close to the original and never cuts off a larger font.
                : new HLineSpacing(HLineSpacingKind.AtLeast, Hwp(Math.Clamp(pitch, size, size * 3))),
            RightToLeft: rightToLeft ? true : null);
        paragraph.MarkFormat = new HCharFormat(Size: (int)(Math.Round(size * 2) * 50));
        Runs(item, paragraph.Inlines, rightToLeft);
        if (fonts is not null && !(align == HAlign.Justify && !fonts.KeepsSpaces && OnlySpacesSqueezed(item, fonts)) && Condensed(item, fonts) is { } tracking)
            Condense(paragraph.Inlines, tracking);
        return paragraph;
    }

    /// <summary>
    /// The line distance of a paragraph set tighter than the font's own line height (Word's natural single spacing is
    /// about 1.15 times the size: typed documents often use "exactly 16 pt" for 14.5 pt text), or null. "At least" cannot
    /// go below the font's height, so every line would grow and a page's worth of lines would drift by 25 points or
    /// more; the distance is kept exactly. Not when a larger word needs the room.
    /// </summary>
    private static double? FixedPitch(Item item, double pitch, double size)
    {
        if (item.Lines.Count < 2 || pitch >= size * 1.15 - 0.3 || pitch < size * 1.0)
            return null;
        return item.Lines.SelectMany(l => l.Words).Any(w => w.Size > size + 0.6) ? null : pitch;
    }

    /// <summary>
    /// Extra space above an item: its distance to the item right above it (in the same column) minus what a line
    /// (or a picture's own height) takes anyway. Items at the top of a column get none.
    /// </summary>
    private static int SpaceBefore(Item item, Item? previous, double lineRatio = 1.2)
    {
        if (previous is null || previous.Bottom <= item.Top - 1 || previous.Right <= item.Left || previous.Left >= item.Right)
            return 0;
        if (!IsRecognized(item) && !IsRecognized(previous))
            return Room(item, previous, lineRatio) is var room and > 0.5 ? Hwp(Math.Min(room, MaxSpace)) : 0;
        // Edges of the line boxes: a text line reaches about 0.25 em below its baseline and 0.95 em above it.
        var above = previous.Lines.Count == 0 ? previous.Bottom : previous.Lines[^1].Baseline - 0.25 * previous.Size;
        var top = item.Lines.Count == 0 ? item.Top : item.Lines[0].Baseline + 0.95 * item.Size;
        // What the item's own line distance adds above its text, under a table or a picture as under a line.
        var normal = item.Lines.Count == 0 ? 0 : (lineRatio - 1.2) * item.Size;
        var extra = above - top - normal;
        return extra > 1 ? Hwp(Math.Min(extra, 72)) : 0;
    }

    /// <summary>
    /// Words joined into runs of equal formatting, with a space between words (not between two CJK words); line ends
    /// become spaces (not inside CJK text or after a hyphen), or
    /// line breaks where the line ended early on purpose. Tabs of a tabbed row stay tabs.
    /// </summary>
    private static void Runs(Item item, List<HInline> output, bool rightToLeft)
    {
        var pieces = new List<(string Text, HCharFormat Format, string? Link)>();
        for (var l = 0; l < item.Lines.Count; l++)
        {
            var line = item.Lines[l];
            // Words in reading order: a tabbed row keeps its parts where they are, from the right in right-to-left text.
            var (words, lineTabs) = line.Tabs.Count == 0 ? (InReadingOrder(line.Words, rightToLeft), line.Tabs)
                : rightToLeft ? PartsFromTheRight(line)
                : (line.Words, line.Tabs);
            // The dot leader of a table-of-contents entry becomes a tab (the paragraph has a right tab with dot leader).
            var leaderIndex = !rightToLeft && ReferenceEquals(words, line.Words) ? line.LeaderIndex : -1;
            for (var w = 0; w < words.Count; w++)
            {
                var word = words[w];
                var text = word.Text;
                string? leaderPage = null;
                if (w == leaderIndex)
                {
                    var leader = LeaderWord.Match(text);
                    text = leader.Groups["title"].Value.TrimEnd();
                    leaderPage = leader.Groups["page"].Value;
                }
                if (text.Length == 0)
                {
                    // No title in this word: the tab, then the page number if it is in this word too.
                    pieces.Add(("\t", word.Format, null));
                    if (!string.IsNullOrEmpty(leaderPage))
                        pieces.Add((leaderPage, word.Format, null));
                    continue;
                }
                if (pieces.Count > 0)
                {
                    var (previousText, previousFormat, previousLink) = pieces[^1];
                    if (w > 0 && lineTabs.Contains(w))
                    {
                        pieces.Add(("\t", word.Format, null));
                    }
                    else if (w > 0)
                    {
                        // Not between two Chinese or Japanese words: an OCR layer (Tesseract's) puts a space after
                        // every word it found, also inside a sentence of Han characters (#691). Korean keeps them.
                        if (word.Glued)
                            text = word.Text;
                        else if (previousLink?.StartsWith(NoteTarget, StringComparison.Ordinal) == true)
                            text = " " + text;
                        else if (previousText != "\t" && !(IsCjk(previousText[^1]) && IsCjk(text[0])))
                            pieces[^1] = (previousText + " ", previousFormat, previousLink);
                    }
                    else if (previousText.EndsWith('-') && previousText.Length > 1 && char.IsLetter(previousText[^2]) && text.Length > 0 && char.IsLower(text[0]))
                    {
                        pieces[^1] = (previousText[..^1], previousFormat, previousLink); // hyphenated at the line end
                    }
                    else if (EndedEarly(item, l, rightToLeft))
                    {
                        pieces.Add(("\n", word.Format, null));
                    }
                    else if (!(IsCjk(previousText[^1]) || IsCjk(text[0])))
                    {
                        pieces[^1] = (previousText + " ", previousFormat, previousLink);
                    }
                }
                pieces.Add((text, word.Format, word.Link));
                if (leaderPage is not null)
                {
                    pieces.Add(("\t", word.Format, null));
                    if (leaderPage.Length > 0)
                        pieces.Add((leaderPage, word.Format, null));
                }
            }
        }

        if (rightToLeft)
            TurnMirroredBrackets(pieces);

        HLink? link = null;
        foreach (var group in Merge(pieces))
        {
            if (group.Text is "\t" or "\n")
            {
                link = null;
                output.Add(group.Text == "\t" ? new HTab(group.Format) : new HLineBreak(group.Format));
                continue;
            }
            var text = new HText(group.Text, group.Format);
            if (group.Link is null)
            {
                link = null;
                output.Add(text);
            }
            else
            {
                if (link is null || link.Target != group.Link)
                {
                    link = new HLink(group.Link);
                    output.Add(link);
                }
                link.Content.Add(text);
            }
        }
    }

    /// <summary>
    /// Whether line <paramref name="l"/> - 1 of the item ended although the first word of line <paramref name="l"/>
    /// would have fitted after it: a line break the author made (an address, a poem). Wrapped text never ends like
    /// that within its own width; past it only when the paragraph is clearly narrower than its column (an indented
    /// block of short lines), not a quote with a right indent.
    /// </summary>
    private static bool EndedEarly(Item item, int l, bool rightToLeft)
    {
        var previous = item.Lines[l - 1];
        var line = item.Lines[l];
        if (previous.Last.Text.EndsWith('-') || RunsOn(previous, line))
            return false;
        if (CapitalTitle(item))
            return true;
        var em = line.Size;
        var column = item.ContainerRight - item.ContainerLeft;
        var firstWord = line.First.Right - line.First.Left;
        if (rightToLeft)
        {
            // Mirrored: right-to-left lines end at the left.
            var start = previous.Left - 0.3 * em - firstWord;
            if (start > item.Left + 0.5 * em)
                return true;
            return start > item.ContainerLeft + 0.5 * em && item.Left - item.ContainerLeft > 0.25 * column;
        }
        var end = previous.Right + 0.3 * em + firstWord;
        if (end < item.Right - 0.5 * em)
            return true;
        // Centred lines ("BỘ CÔNG AN" over "CÔNG AN TỈNH AN GIANG"): the room is on both sides of the shorter line.
        // Measured against the column, not the widest line: a line that wrapped there stays one paragraph line.
        if (CentredLines(item) && previous.Right - previous.Left + 0.3 * em + firstWord < column - em)
            return true;
        return end < item.ContainerRight - 0.5 * em && item.ContainerRight - item.Right > 0.25 * column;
    }

    /// <summary>
    /// Bold lines in capitals sharing their middle: a signer's titles ("KT. GIÁM ĐỐC" / "PHÓ GIÁM ĐỐC", nearly as wide as each
    /// other) or a heading, broken where its writer wanted it.
    /// </summary>
    private static bool CapitalTitle(Item item) =>
        item.Lines.Count >= 2 && item.Lines.All(l => Math.Abs(l.Left + l.Right - item.Left - item.Right) / 2 <= 0.5 * item.Size && IsCapitalLine(l));

    private static bool IsCapitalLine(TextLine line) =>
        line.Words.All(w => w.Format.Bold == true && !w.Text.Any(char.IsLower)) && line.Words.Sum(w => w.Text.Count(char.IsUpper)) >= 6;

    /// <summary>Lines of different widths sharing their middle: a centred paragraph.</summary>
    private static bool CentredLines(Item item)
    {
        if (item.Lines.Count < 2)
            return false;
        if (CapitalTitle(item))
            return true;
        var center = (item.Left + item.Right) / 2;
        var tolerance = Math.Max(3, 0.03 * item.Width);
        return item.Lines.All(l => Math.Abs((l.Left + l.Right) / 2 - center) <= tolerance)
               && item.Lines.Any(l => l.Right - l.Left < item.Width - Math.Max(2, 0.4 * item.Size));
    }

    /// <summary>
    /// A line's words (left to right) in reading order: from right to left in a right-to-left paragraph, with numbers
    /// and Latin words in it kept left to right, and Arabic or Hebrew words in a left-to-right line turned around.
    /// A page that draws its right-to-left text in reading order has them in that order already.
    /// </summary>
    private static List<TextWord> InReadingOrder(List<TextWord> words, bool rightToLeft)
    {
        if (words[0].DrawnForward || (!rightToLeft && !words.Any(w => ComplexScripts.Direction(w.Text) < 0)))
            return words;
        var ordered = rightToLeft ? Enumerable.Reverse(words).ToList() : [.. words];
        var other = rightToLeft ? 1 : -1;
        for (var i = 0; i < ordered.Count; i++)
        {
            if (ComplexScripts.Direction(ordered[i].Text) != other)
                continue;
            // A run of the other direction: its words are turned around, also over neutral words between them.
            var end = i;
            for (var j = i + 1; j < ordered.Count; j++)
            {
                var direction = ComplexScripts.Direction(ordered[j].Text);
                if (direction == -other || (direction == other && rightToLeft && EndsRun(ordered[end].Text, ordered[j].Text)))
                    break;
                if (direction == other)
                    end = j;
            }
            ordered.Reverse(i, end - i + 1);
            MoveEdgeNeutrals(ordered, i, end);
            i = end;
        }
        return ordered;
    }

    /// <summary>
    /// Whether two neighbouring left-to-right words of a right-to-left line belong to separate runs, <paramref name="right"/>
    /// being drawn on the right of <paramref name="left"/>. Numbers alone don't make a run (bidi rule N1: 10, 20 are read
    /// from the right like the text around them), and a bracket that is drawn mirrored belongs to that text, not to the run.
    /// </summary>
    private static bool EndsRun(string right, string left) =>
        (!right.Any(char.IsLetter) && !left.Any(char.IsLetter))
        || (Mirrored.IndexOf(right[0]) is var closing && closing >= 0 && closing % 2 == 1)
        || (Mirrored.IndexOf(left[^1]) is var opening && opening >= 0 && opening % 2 == 0);

    /// <summary>
    /// Punctuation at the edges of a run of the other direction belongs to the text around the run (the bidi algorithm's
    /// rule for neutrals), so it is drawn on the run's far side: "(1)" in Arabic text is drawn ")1(", "2024." as ".2024".
    /// What is drawn at one edge of the words <paramref name="first"/> to <paramref name="last"/> goes back to the other,
    /// nearest to the run first.
    /// </summary>
    private static void MoveEdgeNeutrals(List<TextWord> words, int first, int last)
    {
        var head = words[first].Text;
        var lead = 0;
        while (lead < head.Length && IsEdgeNeutral(head, lead, lead + 1))
            lead++;
        var tail = words[last].Text;
        var trail = 0;
        while (trail < tail.Length && IsEdgeNeutral(tail, tail.Length - 1 - trail, tail.Length - 2 - trail))
            trail++;
        if (lead == 0 && trail == 0)
            return;
        var after = new string([.. head[..lead].Reverse()]);
        var before = new string([.. tail[^trail..].Reverse()]);
        if (first == last)
        {
            words[first] = words[first] with { Text = before + head[lead..^trail] + after };
            return;
        }
        words[first] = words[first] with { Text = before + head[lead..] };
        words[last] = words[last] with { Text = tail[..^trail] + after };
    }

    /// <summary>
    /// Whether the character at <paramref name="index"/> is punctuation that takes the direction of the text around it.
    /// A sign that belongs to a number (50%, $5, 20°) stays with the digit <paramref name="inner"/> next to it.
    /// </summary>
    private static bool IsEdgeNeutral(string text, int index, int inner)
    {
        var ch = text[index];
        if (char.IsLetterOrDigit(ch) || char.IsSurrogate(ch) || IsMark(ch.ToString()))
            return false;
        return !(NumberSigns.Contains(ch) && inner >= 0 && inner < text.Length && char.IsDigit(text[inner]));
    }

    /// <summary>What the bidi algorithm counts as part of a number next to its digits (class ET).</summary>
    private const string NumberSigns = "#$%°±¢£¤¥€₪٪‰‱";

    /// <summary>The parts of a tabbed right-to-left row from the right, each in reading order, and where each part starts.</summary>
    private static (List<TextWord> Words, List<int> Tabs) PartsFromTheRight(TextLine line)
    {
        var words = new List<TextWord>();
        var tabs = new List<int>();
        for (var part = line.Tabs.Count; part >= 0; part--)
        {
            var start = part == 0 ? 0 : line.Tabs[part - 1];
            var end = part == line.Tabs.Count ? line.Words.Count : line.Tabs[part];
            if (words.Count > 0)
                tabs.Add(words.Count);
            words.AddRange(InReadingOrder(line.Words.GetRange(start, end - start), rightToLeft: true));
        }
        return (words, tabs);
    }

    /// <summary>
    /// Right to left a bracket is drawn mirrored, and a PDF's ToUnicode entry may name the glyph it draws instead of the
    /// character it stands for: the paragraph then reads ")text(". Brackets that only pair up the other way round are
    /// turned around; other unpaired ones ("1)") stay.
    /// </summary>
    private static void TurnMirroredBrackets(List<(string Text, HCharFormat Format, string? Link)> pieces)
    {
        var text = string.Concat(pieces.Select(p => p.Text));
        if (!text.Any(c => Mirrored.Contains(c)) || BracketsPair(text) || !BracketsPair(Turned(text)))
            return;
        for (var i = 0; i < pieces.Count; i++)
            pieces[i] = pieces[i] with { Text = Turned(pieces[i].Text) };

        static string Turned(string value) => string.Create(value.Length, value, (span, source) =>
        {
            for (var i = 0; i < source.Length; i++)
            {
                var at = Mirrored.IndexOf(source[i]);
                span[i] = at < 0 ? source[i] : Mirrored[at ^ 1];
            }
        });
    }

    /// <summary>Opening and closing brackets, two by two.</summary>
    private const string Mirrored = "()[]{}«»‹›";

    private static bool BracketsPair(string text)
    {
        var open = new Stack<char>();
        foreach (var ch in text)
        {
            var at = Mirrored.IndexOf(ch);
            if (at < 0)
                continue;
            if (at % 2 == 0)
                open.Push(ch);
            else if (open.Count == 0 || Mirrored.IndexOf(open.Pop()) != at - 1)
                return false;
        }
        return open.Count == 0;
    }

    private static IEnumerable<(string Text, HCharFormat Format, string? Link)> Merge(List<(string Text, HCharFormat Format, string? Link)> pieces)
    {
        var sb = new StringBuilder();
        HCharFormat format = default;
        string? link = null;
        var open = false;
        foreach (var piece in pieces)
        {
            if (open && (piece.Format != format || piece.Link != link || piece.Text is "\t" or "\n" || sb.ToString() is "\t" or "\n"))
            {
                yield return (sb.ToString(), format, link);
                sb.Clear();
            }
            sb.Append(piece.Text);
            (format, link, open) = (piece.Format, piece.Link, true);
        }
        if (open)
            yield return (sb.ToString() is "\t" or "\n" ? sb.ToString() : sb.ToString().TrimEnd(), format, link);
    }

    /// <summary>Chinese and Japanese text has no spaces between words (Korean does).</summary>
    private static bool IsCjk(char ch) => ch is >= '぀' and <= 'ヿ' or >= '㐀' and <= '鿿' or >= '豈' and <= '﫿' or >= '＀' and <= '｠' or >= '　' and <= '〿';

    // ───────────────────────── Helpers ─────────────────────────

    private static double Median(IEnumerable<double> values)
    {
        var sorted = values.OrderBy(v => v).ToList();
        return sorted.Count == 0 ? 0 : sorted[sorted.Count / 2];
    }

    private static string? NullIfBlank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    /// <summary>Plain text of a document read by <see cref="ReadText"/>: paragraphs separated by an empty line.</summary>
    public static string PlainText(HDocument document)
    {
        var sb = new StringBuilder();
        foreach (var paragraph in document.Sections.SelectMany(s => s.Blocks).OfType<HParagraph>())
        {
            var text = string.Concat(paragraph.Inlines.SelectMany(i => i is HLink link ? link.Content : [i]).Select(i => i switch
            {
                HText t => t.Text,
                HTab => "\t",
                HLineBreak => "\r\n",
                _ => "",
            })).Trim();
            if (text.Length == 0)
                continue;
            if (sb.Length > 0)
                sb.Append("\r\n\r\n");
            sb.Append(text);
        }
        return sb.Length == 0 ? "" : sb.Append("\r\n").ToString();
    }
}
