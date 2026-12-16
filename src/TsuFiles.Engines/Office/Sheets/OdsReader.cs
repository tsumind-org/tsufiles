// ODS (OpenDocument spreadsheet, LibreOffice Calc) → Workbook, read directly from content.xml, styles.xml and
// settings.xml without LibreOffice: sheets, repeated rows and columns (the huge empty repeats that end every sheet
// are skipped, not expanded), merged cells, values with the text Calc shows (the cached text:p), number formats as
// Excel codes (OdsNumberStyles), cell styles (font, colour, fill, borders, alignment, wrapping), column widths, row
// heights, hidden rows / columns / sheets, frozen rows and the page style (margins, grid, page headers and footers).
// Charts, images, comments and conditional formats are not read.

using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using TsuFiles.Core.Conversion;
using TsuFiles.Engines.Infrastructure;

namespace TsuFiles.Engines.Office.Sheets;

internal sealed class OdsReader
{
    private static readonly XNamespace Office = "urn:oasis:names:tc:opendocument:xmlns:office:1.0";
    private static readonly XNamespace Table = "urn:oasis:names:tc:opendocument:xmlns:table:1.0";
    private static readonly XNamespace Text = "urn:oasis:names:tc:opendocument:xmlns:text:1.0";
    private static readonly XNamespace Config = "urn:oasis:names:tc:opendocument:xmlns:config:1.0";
    private static readonly XNamespace Manifest = "urn:oasis:names:tc:opendocument:xmlns:manifest:1.0";
    private static readonly XNamespace Style = OdsNumberStyles.Style;
    private static readonly XNamespace Fo = OdsNumberStyles.Fo;
    private static readonly XNamespace Number = OdsNumberStyles.Number;

    /// <summary>Excel's sheet size; ODS sheets repeat their last empty row and column up to (at least) it.</summary>
    private const int MaxRows = 1_048_576;
    private const int MaxColumns = 16_384;

    /// <summary>
    /// Empty but formatted cells repeated more often than this are the formatted rest of a row or sheet (a coloured
    /// column, a bordered page), not content worth a table cell each.
    /// </summary>
    private const int MaxStyledRepeat = 256;

    /// <summary>
    /// Most spaces one text:s stands for. It stands for a run of spaces in the text, rarely more than a line of them;
    /// its count is the file's to choose, and a billion would be gigabytes of spaces from a few bytes.
    /// </summary>
    private const int MaxSpaces = 1024;

    /// <summary>All cell text of a workbook together: no more characters than its content.xml may hold.</summary>
    private const long MaxTextCharacters = BoundedXml.MaxPartBytes;

    /// <summary>
    /// Most cells (and merges) a workbook expands to. Repeated rows and columns with text are expanded one cell each;
    /// a few bytes can repeat a cell over a whole sheet (1,048,576 × 16,384), far more than any real sheet holds.
    /// </summary>
    private const long MaxCells = 10_000_000;

    /// <summary>Points per character of column width (7 pixels of Calibri 11 at 96 dpi), as in the XLSX writer.</summary>
    internal const double PointsPerCharacter = 5.25;

    private readonly Dictionary<(string Family, string Name), XElement> _styles = [];
    private readonly Dictionary<string, XElement> _dataStyles = [];
    private readonly Dictionary<string, (CellStyle Style, string? DataStyle)> _cellStyles = [];
    private readonly Dictionary<(string Cell, string Spans), CellStyle?> _spanFonts = [];
    private readonly Dictionary<string, string?> _formats = [];
    private readonly Dictionary<string, int> _frozenRows = [];
    private readonly NumberFormatter _formatter = new();
    private XElement? _defaultCellStyle;
    private readonly Dictionary<string, XElement> _pageLayouts = [];
    private readonly Dictionary<string, XElement> _masterPages = [];
    private long _textLeft = MaxTextCharacters;
    private long _cellsLeft = MaxCells;

    /// <summary>Reads every visible sheet of <paramref name="path"/>.</summary>
    public static Workbook Read(string path)
    {
        using var zip = ZipFile.OpenRead(path);
        if (IsEncrypted(zip))
            throw new InvalidDataException("The spreadsheet is protected with a password (encrypted). Remove the password in LibreOffice and convert it again.");
        var content = Load(zip, "content.xml") ?? throw new InvalidDataException("The file is not an OpenDocument spreadsheet (no content.xml).");
        var spreadsheet = content.Root?.Element(Office + "body")?.Element(Office + "spreadsheet")
                          ?? throw new InvalidDataException("The file is not an OpenDocument spreadsheet (no office:spreadsheet).");

        var reader = new OdsReader();
        reader.ReadStyles(Load(zip, "styles.xml"), content);
        reader.ReadSettings(Load(zip, "settings.xml"));
        var book = new Workbook();
        foreach (var table in spreadsheet.Elements(Table + "table"))
        {
            var tableStyle = reader.Find("table", (string?)table.Attribute(Table + "style-name"));
            if ((string?)tableStyle?.Element(Style + "table-properties")?.Attribute(Table + "display") != "false")
            {
                var sheet = reader.ReadTable(table);
                reader.ReadPage(sheet, (string?)tableStyle?.Attribute(Style + "master-page-name"));
                book.Sheets.Add(sheet);
            }
        }
        return book;
    }

    private static XDocument? Load(ZipArchive zip, string name)
    {
        if (zip.GetEntry(name) is not { } entry)
            return null;
        // Whitespace is meaningful inside paragraphs (a space between two spans).
        return BoundedXml.Part(entry, LoadOptions.PreserveWhitespace);
    }

    /// <summary>Encrypted packages keep a readable manifest that lists how each part is encrypted.</summary>
    private static bool IsEncrypted(ZipArchive zip) =>
        Load(zip, "META-INF/manifest.xml")?.Descendants(Manifest + "encryption-data").Any() == true;

    // ───────────────────────── Styles ─────────────────────────

    private void ReadStyles(XDocument? styles, XDocument content)
    {
        var containers = new[]
        {
            styles?.Root?.Element(Office + "styles"),
            styles?.Root?.Element(Office + "automatic-styles"),
            content.Root?.Element(Office + "automatic-styles"),
        };
        foreach (var element in containers.Where(c => c is not null).SelectMany(c => c!.Elements()))
        {
            var name = (string?)element.Attribute(Style + "name");
            if (element.Name == Style + "default-style" && (string?)element.Attribute(Style + "family") == "table-cell")
                _defaultCellStyle = element;
            else if (element.Name == Style + "style" && name is not null)
                _styles[((string?)element.Attribute(Style + "family") ?? "", name)] = element;
            else if (element.Name.Namespace == Number && name is not null)
                _dataStyles[name] = element;
            else if (element.Name == Style + "page-layout" && name is not null)
                _pageLayouts[name] = element;
        }
        foreach (var master in styles?.Root?.Element(Office + "master-styles")?.Elements(Style + "master-page") ?? [])
            if ((string?)master.Attribute(Style + "name") is { } name)
                _masterPages[name] = master;
    }

    /// <summary>
    /// The print settings of the table's page style (LibreOffice: Format → Page Style; "Default" when the table names
    /// none): margins, orientation, "Reduce/enlarge printout" percentage and whether the grid prints. ODF measures the
    /// top and bottom margins to the header and footer, which take their height (and spacing) from the page.
    /// </summary>
    private void ReadPage(Worksheet sheet, string? masterName)
    {
        // Calc's own default: grid not printed.
        sheet.PrintGridLines = false;
        if (!_masterPages.TryGetValue(masterName ?? "Default", out var master))
            return;
        ReadHeadersAndFooters(sheet, master);
        if ((string?)master.Attribute(Style + "page-layout-name") is not { } layoutName
            || !_pageLayouts.TryGetValue(layoutName, out var layout)
            || layout.Element(Style + "page-layout-properties") is not { } page)
            return;

        sheet.PrintGridLines = ((string?)page.Attribute(Style + "print"))?.Split(' ').Contains("grid") == true;
        sheet.Landscape = (string?)page.Attribute(Style + "print-orientation") == "landscape";
        var scaleTo = (string?)page.Attribute(Style + "scale-to");
        if (scaleTo is not null && page.Attribute(Style + "scale-to-pages") is null && page.Attribute(Style + "scale-to-X") is null
            && double.TryParse(scaleTo.TrimEnd('%'), NumberStyles.Float, CultureInfo.InvariantCulture, out var percent)
            && percent is >= 10 and <= 400 && Math.Abs(percent - 100) > 0.5)
            sheet.PrintScale = (int)Math.Round(percent);
        if (int.TryParse((string?)page.Attribute(Style + "first-page-number"), out var first) && first is > 0 and < 100000)
            sheet.FirstPageNumber = first;

        double Inches(XElement? element, string name) => (Points((string?)element?.Attribute(Fo + name)) ?? 0) / 72;
        // A header (shown) adds its height and the spacing below it to the margin above the table.
        double Extra(string part)
        {
            var shown = master.Element(Style + part) is { } content && (string?)content.Attribute(Style + "display") != "false";
            var props = layout.Element(Style + part + "-style")?.Element(Style + "header-footer-properties");
            return shown && props is not null ? Inches(props, "min-height") + Inches(props, part == "header" ? "margin-bottom" : "margin-top") : 0;
        }
        var normal = PageMargins.Normal;
        double Margin(string name, double fallback) => page.Attribute(Fo + name) is null ? fallback : Inches(page, name);
        var top = Margin("margin-top", normal.Header);
        var bottom = Margin("margin-bottom", normal.Footer);
        sheet.Margins = new PageMargins(Margin("margin-left", normal.Left), Margin("margin-right", normal.Right),
            top + Extra("header"), bottom + Extra("footer"), top, bottom).Sane();
    }

    /// <summary>
    /// The page style's header and footer (LibreOffice: Format → Page Style → Header / Footer) as Excel header codes, which
    /// SheetHeaderFooter prints: style:region-left / -center / -right become &amp;L / &amp;C / &amp;R (content without regions is
    /// centred), the page number, page count, sheet name, date and time fields &amp;P, &amp;N, &amp;A, &amp;D and &amp;T, and a span's
    /// bold, italic, underline, size and colour the matching codes. The file name field prints nothing, as &amp;F does.
    /// style:header-first (ODF 1.3) is the first page's own header; style:display="false" on it means "same as the others".
    /// </summary>
    private void ReadHeadersAndFooters(Worksheet sheet, XElement master)
    {
        sheet.Header = HeaderCode(master.Element(Style + "header"));
        sheet.Footer = HeaderCode(master.Element(Style + "footer"));
        var firstHeader = master.Element(Style + "header-first");
        var firstFooter = master.Element(Style + "footer-first");
        bool Own(XElement? first) => first is not null && (string?)first.Attribute(Style + "display") != "false";
        if (Own(firstHeader) || Own(firstFooter))
        {
            sheet.DifferentFirst = true;
            sheet.FirstHeader = Own(firstHeader) ? HeaderCode(firstHeader) : sheet.Header;
            sheet.FirstFooter = Own(firstFooter) ? HeaderCode(firstFooter) : sheet.Footer;
        }
    }

    /// <summary>The longest header code built; Excel allows 255 characters, SheetHeaderFooter reads 1024.</summary>
    private const int MaxHeaderCode = 1024;

    /// <summary>Excel's header code for an ODF header or footer, or null when it is hidden or prints nothing.</summary>
    private string? HeaderCode(XElement? part)
    {
        if (part is null || (string?)part.Attribute(Style + "display") == "false")
            return null;
        // Calc prints headers in the Default cell style's font: 10 pt unless the file changes it.
        var defaultFont = CellStyleOf("Default").Style;
        var baseFont = CellStyle.Default with { FontSize = defaultFont.FontSize ?? 10, FontName = defaultFont.FontName };
        var code = new StringBuilder();
        var printed = false;
        var current = baseFont with { FontSize = null }; // the first text sets the size

        void Switch(CellStyle font)
        {
            if (font.Bold != current.Bold)
                code.Append("&B");
            if (font.Italic != current.Italic)
                code.Append("&I");
            if (font.Underline != current.Underline)
                code.Append("&U");
            if (font.FontSize != current.FontSize && font.FontSize is { } size)
                // Always three digits, so a number that follows is not read as part of the size.
                code.Append('&').Append(Math.Clamp((int)Math.Round(size), 1, 409).ToString("000", CultureInfo.InvariantCulture));
            if (font.Color != current.Color)
                code.Append("&K").Append(font.Color is { Length: 7 } color ? color[1..] : "000000");
            current = font;
        }
        void Write(string text, CellStyle font)
        {
            if (text.Length == 0)
                return;
            Switch(font);
            printed |= !string.IsNullOrWhiteSpace(text);
            code.Append(text.Replace("&", "&&", StringComparison.Ordinal));
        }
        void Field(string field, CellStyle font)
        {
            Switch(font);
            printed = true;
            code.Append(field);
        }
        void Inlines(XElement element, CellStyle font, int depth)
        {
            if (depth > 20)
                return;
            foreach (var node in element.Nodes())
            {
                if (code.Length > MaxHeaderCode)
                    return;
                if (node is XText text)
                {
                    Write(text.Value, font);
                    continue;
                }
                if (node is not XElement child)
                    continue;
                var name = child.Name;
                if (name == Text + "span")
                {
                    var props = StyleProperties.FontOf(font);
                    var chain = new List<XElement>();
                    for (var style = Find("text", (string?)child.Attribute(Text + "style-name")); style is not null && chain.Count < 20;
                         style = Find("text", (string?)style.Attribute(Style + "parent-style-name")))
                        chain.Insert(0, style);
                    foreach (var style in chain)
                        props.ApplyText(style);
                    var span = props.ToCellStyle();
                    Inlines(child, font with { Bold = span.Bold, Italic = span.Italic, Underline = span.Underline, FontSize = span.FontSize, Color = span.Color }, depth + 1);
                }
                else if (name == Text + "s")
                    Write(new string(' ', Math.Clamp(int.TryParse((string?)child.Attribute(Text + "c"), out var count) ? count : 1, 1, 100)), font);
                else if (name == Text + "tab" || name == Text + "line-break")
                    Write(" ", font);
                else if (name == Text + "page-number")
                    Field("&P", font);
                else if (name == Text + "page-count")
                    Field("&N", font);
                else if (name == Text + "sheet-name")
                    Field("&A", font);
                else if (name == Text + "date")
                    Field("&D", font);
                else if (name == Text + "time")
                    Field("&T", font);
                else if (name == Text + "file-name" || name == Text + "note" || name == Text + "annotation")
                {
                    // The file name (as &F) and comments print nothing.
                }
                else
                    Inlines(child, font, depth + 1); // text:title and other fields show the text Calc saved; text:a its text
            }
        }
        void Paragraphs(XElement region)
        {
            var first = true;
            foreach (var paragraph in region.Elements(Text + "p"))
            {
                if (!first)
                    Write(" ", current);
                first = false;
                Inlines(paragraph, baseFont, 0);
            }
        }

        var regions = new[] { ("&L", "region-left"), ("&C", "region-center"), ("&R", "region-right") }
            .Select(r => (r.Item1, Region: part.Element(Style + r.Item2))).Where(r => r.Region is not null).ToList();
        if (regions.Count == 0)
        {
            code.Append("&C");
            Paragraphs(part);
        }
        foreach (var (section, region) in regions)
        {
            code.Append(section);
            Paragraphs(region!);
        }
        return printed ? code.ToString() : null;
    }

    private XElement? Find(string family, string? name) =>
        name is not null && _styles.TryGetValue((family, name), out var style) ? style : null;

    /// <summary>A cell style with its parents and the default style applied, and its data style name.</summary>
    private (CellStyle Style, string? DataStyle) CellStyleOf(string? name)
    {
        name ??= "Default";
        if (_cellStyles.TryGetValue(name, out var cached))
            return cached;

        var chain = new List<XElement>();
        for (var style = Find("table-cell", name); style is not null && chain.Count < 20; style = Find("table-cell", (string?)style.Attribute(Style + "parent-style-name")))
            chain.Insert(0, style);
        if (_defaultCellStyle is not null)
            chain.Insert(0, _defaultCellStyle);

        var props = new StyleProperties();
        string? dataStyle = null;
        foreach (var style in chain)
        {
            props.Apply(style);
            dataStyle = (string?)style.Attribute(Style + "data-style-name") ?? dataStyle;
        }
        return _cellStyles[name] = (props.ToCellStyle(), dataStyle);
    }

    /// <summary>The Excel format code of a data style (cached), null when there is none.</summary>
    private string? FormatOf(string? dataStyle)
    {
        if (dataStyle is null)
            return null;
        if (!_formats.TryGetValue(dataStyle, out var format))
        {
            _formats[dataStyle] = format = _dataStyles.TryGetValue(dataStyle, out var style)
                ? OdsNumberStyles.ToExcel(style, name => _dataStyles.GetValueOrDefault(name))
                : null;
        }
        return format;
    }

    /// <summary>
    /// The font of text inside nested text:span elements (outermost first) of a cell in <paramref name="cellStyleName"/>:
    /// the cell's font with each span's text style on top (a span says only what changes, fo:font-style="italic" keeps
    /// the cell's bold). Null when the spans change nothing.
    /// </summary>
    private CellStyle? SpanFont(string? cellStyleName, IReadOnlyList<string> spans)
    {
        var key = (cellStyleName ?? "Default", string.Join('\n', spans));
        if (_spanFonts.TryGetValue(key, out var cached))
            return cached;
        var cell = CellStyleOf(cellStyleName).Style;
        var props = StyleProperties.FontOf(cell);
        foreach (var span in spans)
        {
            var chain = new List<XElement>();
            for (var style = Find("text", span); style is not null && chain.Count < 20; style = Find("text", (string?)style.Attribute(Style + "parent-style-name")))
                chain.Insert(0, style);
            foreach (var style in chain)
                props.ApplyText(style);
        }
        var spanStyle = props.ToCellStyle();
        var font = cell with
        {
            Bold = spanStyle.Bold,
            Italic = spanStyle.Italic,
            Underline = spanStyle.Underline,
            Strike = spanStyle.Strike,
            FontSize = spanStyle.FontSize,
            FontName = spanStyle.FontName,
            Color = spanStyle.Color,
        };
        return _spanFonts[key] = font == cell ? null : font;
    }

    /// <summary>Formatting properties of one style; unset ones inherit from the parent style.</summary>
    private sealed class StyleProperties
    {
        private bool? _bold, _italic, _underline, _strike, _wrap;
        private double? _size;
        private string? _fontName;
        private string? _color, _fill, _textAlign, _alignSource, _verticalAlign;
        private CellBorder? _left, _right, _top, _bottom;

        /// <summary>Properties holding the font of <paramref name="style"/>, for a span's text style to go on top.</summary>
        public static StyleProperties FontOf(CellStyle style) => new()
        {
            _bold = style.Bold,
            _italic = style.Italic,
            _underline = style.Underline,
            _strike = style.Strike,
            _size = style.FontSize,
            _fontName = style.FontName,
            _color = style.Color,
        };

        public void Apply(XElement style)
        {
            ApplyText(style);
            ApplyCell(style);
        }

        /// <summary>style:text-properties: the font.</summary>
        public void ApplyText(XElement style)
        {
            if (style.Element(Style + "text-properties") is { } text)
            {
                if ((Attr(text, Fo + "font-weight") ?? Attr(text, Style + "font-weight-asian")) is { } weight)
                    _bold = weight == "bold" || int.TryParse(weight, out var w) && w >= 600;
                if ((Attr(text, Fo + "font-style") ?? Attr(text, Style + "font-style-asian")) is { } italic)
                    _italic = italic is "italic" or "oblique";
                if (Attr(text, Style + "text-underline-style") is { } underline)
                    _underline = underline != "none";
                if (Attr(text, Style + "text-line-through-style") is { } strike)
                    _strike = strike != "none";
                if (Points(Attr(text, Fo + "font-size")) is { } size)
                    _size = size;
                // style:font-name names a font-face declaration, which LibreOffice names after the family.
                if ((Attr(text, Style + "font-name") ?? Attr(text, Fo + "font-family"))?.Trim().Trim('\'', '"') is { Length: > 0 } fontName)
                    _fontName = fontName;
                if (Color(Attr(text, Fo + "color")) is { } color)
                    _color = color;
            }
        }

        private void ApplyCell(XElement style)
        {
            if (style.Element(Style + "table-cell-properties") is { } cell)
            {
                if (Attr(cell, Fo + "background-color") is { } fill)
                    _fill = fill == "transparent" ? null : Color(fill);
                if (Attr(cell, Fo + "border") is { } all)
                    _left = _right = _top = _bottom = Border(all);
                _left = Border(Attr(cell, Fo + "border-left")) ?? _left;
                _right = Border(Attr(cell, Fo + "border-right")) ?? _right;
                _top = Border(Attr(cell, Fo + "border-top")) ?? _top;
                _bottom = Border(Attr(cell, Fo + "border-bottom")) ?? _bottom;
                _verticalAlign = Attr(cell, Style + "vertical-align") ?? _verticalAlign;
                if (Attr(cell, Fo + "wrap-option") is { } wrap)
                    _wrap = wrap == "wrap";
                _alignSource = Attr(cell, Style + "text-align-source") ?? _alignSource;
            }
            if (Attr(style.Element(Style + "paragraph-properties"), Fo + "text-align") is { } align)
                _textAlign = align;
        }

        public CellStyle ToCellStyle() => new()
        {
            Bold = _bold ?? false,
            Italic = _italic ?? false,
            Underline = _underline ?? false,
            Strike = _strike ?? false,
            FontSize = _size,
            FontName = _fontName,
            Color = _color,
            Fill = _fill,
            // "value-type" = Calc's automatic alignment (numbers right, text left), like Excel's General.
            Align = _alignSource == "value-type" ? CellAlign.General : _textAlign switch
            {
                "start" or "left" or "justify" => CellAlign.Left,
                "center" => CellAlign.Center,
                "end" or "right" => CellAlign.Right,
                _ => CellAlign.General,
            },
            VerticalAlign = _verticalAlign switch
            {
                "top" => CellVerticalAlign.Top,
                "middle" => CellVerticalAlign.Center,
                _ => CellVerticalAlign.Bottom,
            },
            Wrap = _wrap ?? false,
            Left = _left ?? CellBorder.None,
            Right = _right ?? CellBorder.None,
            Top = _top ?? CellBorder.None,
            Bottom = _bottom ?? CellBorder.None,
        };

        private static string? Attr(XElement? element, XName name) => (string?)element?.Attribute(name);

        /// <summary>"0.75pt solid #000000" → the Excel border style of that weight and pattern.</summary>
        private static CellBorder? Border(string? value)
        {
            if (value is null)
                return null;
            var parts = value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var pattern = parts.FirstOrDefault(p => p is "solid" or "dotted" or "dashed" or "dot-dash" or "dot-dot-dash" or "double" or "groove" or "ridge" or "inset" or "outset" or "fine-dashed" or "dash-dot" or "dash-dot-dot" or "none" or "hidden");
            if (pattern is null or "none" or "hidden")
                return CellBorder.None;
            var width = parts.Select(Points).FirstOrDefault(p => p is not null) ?? 0.75;
            var color = parts.Select(Color).FirstOrDefault(c => c is not null);
            var style = pattern switch
            {
                "double" => "double",
                "dotted" => "dotted",
                "dashed" or "fine-dashed" => width > 1.1 ? "mediumDashed" : "dashed",
                "dot-dash" or "dash-dot" => width > 1.1 ? "mediumDashDot" : "dashDot",
                "dot-dot-dash" or "dash-dot-dot" => width > 1.1 ? "mediumDashDotDot" : "dashDotDot",
                _ => width < 0.3 ? "hair" : width <= 1.1 ? "thin" : width <= 2.1 ? "medium" : "thick",
            };
            return new CellBorder(style, color);
        }
    }

    /// <summary>"#1f4e79" → "#1F4E79"; null for anything else.</summary>
    private static string? Color(string? value) =>
        value is { Length: 7 } && value[0] == '#' && value.Skip(1).All(char.IsAsciiHexDigit) ? value.ToUpperInvariant() : null;

    /// <summary>An ODF length ("2.258cm", "0.889in", "15pt") in points; null for percentages and garbage.</summary>
    internal static double? Points(string? length)
    {
        if (string.IsNullOrEmpty(length))
            return null;
        var unit = length.TrimStart('-', '+', '.', '0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
        if (!double.TryParse(length.AsSpan(0, length.Length - unit.Length), NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
            return null;
        return unit switch
        {
            "pt" => value,
            "in" => value * 72,
            "cm" => value * 72 / 2.54,
            "mm" => value * 72 / 25.4,
            "pc" => value * 12,
            "px" => value * 0.75,
            _ => null,
        };
    }

    // ───────────────────────── Settings ─────────────────────────

    /// <summary>Frozen rows per sheet (the view settings Calc saves in settings.xml).</summary>
    private void ReadSettings(XDocument? settings)
    {
        var tables = settings?.Descendants(Config + "config-item-map-named").FirstOrDefault(m => (string?)m.Attribute(Config + "name") == "Tables");
        foreach (var entry in tables?.Elements(Config + "config-item-map-entry") ?? [])
        {
            string? Item(string name) => (string?)entry.Elements(Config + "config-item").FirstOrDefault(i => (string?)i.Attribute(Config + "name") == name);
            if (Item("VerticalSplitMode") == "2" && int.TryParse(Item("VerticalSplitPosition"), out var rows) && rows > 0 && (string?)entry.Attribute(Config + "name") is { } sheet)
                _frozenRows[sheet] = rows;
        }
    }

    // ───────────────────────── Sheets ─────────────────────────

    private sealed record Span(int Start, int Count, double? Size, bool Hidden, string? DefaultStyle);

    private sealed record RepeatedCell(int Column, int Count, SheetCell? Cell, int ColumnSpan, int RowSpan);

    private Worksheet ReadTable(XElement table)
    {
        var name = (string?)table.Attribute(Table + "name") ?? "Sheet";
        var sheet = new Worksheet(name);

        var columns = new List<Span>();
        var c = 0;
        foreach (var (column, _) in Children(table, "table-column", "table-header-columns", "table-column-group", "table-columns"))
        {
            if (c >= MaxColumns)
                break;
            var count = Math.Min(Repeat(column, "number-columns-repeated"), MaxColumns - c);
            var width = Points((string?)Find("table-column", (string?)column.Attribute(Table + "style-name"))?.Element(Style + "table-column-properties")?.Attribute(Style + "column-width"));
            columns.Add(new Span(c, count, width / PointsPerCharacter, IsCollapsed(column), (string?)column.Attribute(Table + "default-cell-style-name")));
            c += count;
        }

        var rows = new List<Span>();
        var r = 0;
        var headerRows = 0;
        foreach (var (row, header) in Children(table, "table-row", "table-header-rows", "table-row-group", "table-rows"))
        {
            if (r >= MaxRows)
                break;
            var count = Math.Min(Repeat(row, "number-rows-repeated"), MaxRows - r);
            var properties = Find("table-row", (string?)row.Attribute(Table + "style-name"))?.Element(Style + "table-row-properties");
            // Calc saves every row's height; only rows not sized to their content have a custom one.
            var height = (string?)properties?.Attribute(Style + "use-optimal-row-height") == "true" ? null : Points((string?)properties?.Attribute(Style + "row-height"));
            rows.Add(new Span(r, count, height, IsCollapsed(row), null));
            if (header && headerRows == r)
                headerRows += count;

            var cells = Cells(row, columns);
            var hasText = cells.Any(run => run.Cell is { Text.Length: > 0 } || run.ColumnSpan > 1 || run.RowSpan > 1);
            var copies = hasText ? count : cells.Any(run => run.Cell is not null) && count <= MaxStyledRepeat ? count : 0;
            _cellsLeft -= (long)copies * cells.Sum(run => (long)run.Count);
            if (_cellsLeft < 0)
                throw new ConversionRefusedException("error.document_too_large", $"{name}: over {MaxCells:N0} cells");
            for (var copy = 0; copy < copies; copy++)
            {
                foreach (var run in cells)
                {
                    for (var i = 0; i < run.Count; i++)
                    {
                        if (run.Cell is not null)
                            sheet.Set(r + copy, run.Column + i, run.Cell);
                        if (run.ColumnSpan > 1 || run.RowSpan > 1)
                            sheet.Merges.Add(new CellRange(r + copy, run.Column + i, r + copy + run.RowSpan - 1, run.Column + i + run.ColumnSpan - 1));
                    }
                }
            }
            r += count;
        }

        // Widths, heights and hidden flags only matter where the sheet has something; the repeats reach the
        // last row and column of the sheet.
        var used = sheet.UsedRange();
        var right = Math.Max(used?.Right ?? -1, sheet.Merges.Count > 0 ? sheet.Merges.Max(m => m.Right) : -1);
        var bottom = Math.Max(used?.Bottom ?? -1, sheet.Merges.Count > 0 ? sheet.Merges.Max(m => m.Bottom) : -1);
        foreach (var span in columns)
        {
            for (var i = span.Start; i < span.Start + span.Count && i <= right; i++)
            {
                if (span.Size is { } width)
                    sheet.ColumnWidths[i] = Math.Round(width, 4);
                if (span.Hidden)
                    sheet.HiddenColumns.Add(i);
            }
            if (span.Size is { } rest && span.Start <= right + 1 && right + 1 < span.Start + span.Count)
                sheet.DefaultColumnWidth = Math.Round(rest, 4);
        }
        foreach (var span in rows)
        {
            for (var i = span.Start; i < span.Start + span.Count && i <= bottom; i++)
            {
                if (span.Size is { } height)
                    sheet.RowHeights[i] = Math.Round(height, 2);
                if (span.Hidden)
                    sheet.HiddenRows.Add(i);
            }
        }
        sheet.FrozenRows = _frozenRows.TryGetValue(name, out var frozen) ? frozen : headerRows;
        return sheet;
    }

    /// <summary>Rows (or columns) of a table in order, also inside groups; the flag marks header rows.</summary>
    private static IEnumerable<(XElement Element, bool Header)> Children(XElement parent, string item, string header, params string[] groups)
    {
        foreach (var element in parent.Elements())
        {
            if (element.Name == Table + item)
                yield return (element, false);
            else if (element.Name == Table + header)
            {
                foreach (var (child, _) in Children(element, item, header, groups))
                    yield return (child, true);
            }
            else if (groups.Any(g => element.Name == Table + g))
            {
                foreach (var child in Children(element, item, header, groups))
                    yield return child;
            }
        }
    }

    private static int Repeat(XElement element, string attribute) =>
        int.TryParse((string?)element.Attribute(Table + attribute), out var count) && count > 0 ? count : 1;

    private static bool IsCollapsed(XElement element) => (string?)element.Attribute(Table + "visibility") is "collapse" or "filter";

    /// <summary>The cells of one row element as runs of repeated cells; covered cells (inside a merge) stay empty.</summary>
    private List<RepeatedCell> Cells(XElement row, List<Span> columns)
    {
        var runs = new List<RepeatedCell>();
        var rowDefault = (string?)row.Attribute(Table + "default-cell-style-name");
        var c = 0;
        foreach (var element in row.Elements())
        {
            var covered = element.Name == Table + "covered-table-cell";
            if (!covered && element.Name != Table + "table-cell")
                continue;
            if (c >= MaxColumns)
                break;
            var count = Math.Min(Repeat(element, "number-columns-repeated"), MaxColumns - c);
            if (!covered)
            {
                var styleName = (string?)element.Attribute(Table + "style-name") ?? rowDefault ?? columns.FirstOrDefault(s => s.Start <= c && c < s.Start + s.Count)?.DefaultStyle;
                var cell = Cell(element, styleName);
                if (cell is { HasContent: false } || cell is { Text.Length: 0 } && count > MaxStyledRepeat)
                    cell = null;
                var columnSpan = Repeat(element, "number-columns-spanned");
                var rowSpan = Repeat(element, "number-rows-spanned");
                if (cell is not null || columnSpan > 1 || rowSpan > 1)
                    runs.Add(new RepeatedCell(c, count, cell, columnSpan, rowSpan));
            }
            c += count;
        }
        return runs;
    }

    private SheetCell Cell(XElement element, string? styleName)
    {
        var (style, dataStyle) = CellStyleOf(styleName);
        var type = (string?)element.Attribute(Office + "value-type");
        double? value = null;
        switch (type)
        {
            case "float" or "percentage" or "currency":
                if (double.TryParse((string?)element.Attribute(Office + "value"), NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
                    value = number;
                break;
            case "date":
                if (DateTimeOffset.TryParse((string?)element.Attribute(Office + "date-value"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date))
                    value = NumberFormatter.ToSerial(date.DateTime);
                break;
            case "time":
                try
                {
                    value = XmlConvert.ToTimeSpan((string?)element.Attribute(Office + "time-value") ?? "").TotalDays;
                }
                catch (FormatException) { }
                break;
            case "boolean":
                value = (string?)element.Attribute(Office + "boolean-value") is "true" or "1" ? 1 : 0;
                break;
        }

        var (text, runs) = Paragraphs(element, styleName);
        if (runs is not null && type is null or "string")
            return new SheetCell(text!, style) { Runs = runs };
        if (type == "boolean")
            return new SheetCell(text ?? (value == 1 ? "TRUE" : "FALSE"), style) { Value = value, IsBoolean = true };
        if (value is not { } v)
            return new SheetCell(text ?? (string?)element.Attribute(Office + "string-value") ?? "", style);

        var format = FormatOf(dataStyle) ?? type switch
        {
            "date" => v == Math.Floor(v) ? "yyyy-mm-dd" : "yyyy-mm-dd hh:mm:ss",
            "time" => "hh:mm:ss",
            "percentage" => "0%",
            _ => null,
        };
        format = NumberFormatter.IsGeneral(format) ? null : format;
        // text:p is what Calc showed when it saved; files written by other programs may leave it out.
        return new SheetCell(text ?? _formatter.Format(v, format), style, IsNumber: true) { Value = v, NumberFormat = format };
    }

    /// <summary>
    /// The text of a cell: its paragraphs joined by line breaks (null when it has none), and its runs when text:span
    /// elements change the font of part of it (Calc's rich text: an italic note under a bold title); null otherwise.
    /// A cell with runs is text: Calc only keeps spans in text cells.
    /// </summary>
    private (string? Text, IReadOnlyList<CellRun>? Runs) Paragraphs(XElement cell, string? styleName)
    {
        var paragraphs = cell.Elements().Where(e => e.Name == Text + "p" || e.Name == Text + "h").ToList();
        if (paragraphs.Count == 0)
            return (null, null);
        var sb = new StringBuilder();
        var marks = new List<(int Start, CellStyle? Font)>();
        var spans = new List<string>();
        for (var i = 0; i < paragraphs.Count; i++)
        {
            if (i > 0)
                sb.Append('\n');
            Inline(paragraphs[i], sb, marks, spans, styleName);
        }
        var text = sb.ToString();
        if (!marks.Any(m => m.Font is not null))
            return (text, null);
        var runs = new List<CellRun>();
        if (marks[0].Start > 0)
            runs.Add(new CellRun(text[..marks[0].Start], null));
        for (var i = 0; i < marks.Count; i++)
        {
            var end = i + 1 < marks.Count ? marks[i + 1].Start : text.Length;
            if (end > marks[i].Start)
                runs.Add(new CellRun(text[marks[i].Start..end], marks[i].Font));
        }
        return (text, runs);
    }

    /// <summary>
    /// Appends the text of <paramref name="element"/>; each time the font changes (entering or leaving a styled
    /// text:span) it notes where in <paramref name="sb"/> the new font starts.
    /// </summary>
    private void Inline(XElement element, StringBuilder sb, List<(int Start, CellStyle? Font)> marks, List<string> spans, string? styleName)
    {
        void Mark()
        {
            var font = spans.Count == 0 ? null : SpanFont(styleName, spans);
            if (marks.Count == 0 ? font is not null : marks[^1].Font != font)
            {
                if (marks.Count > 0 && marks[^1].Start == sb.Length)
                    marks[^1] = (sb.Length, font);
                else
                    marks.Add((sb.Length, font));
            }
        }

        foreach (var node in element.Nodes())
        {
            if (node is XText text)
            {
                Mark();
                Spend(text.Value.Length);
                // ODF collapses white space in text; extra spaces are text:s elements.
                foreach (var ch in text.Value)
                {
                    var c = ch is '\t' or '\r' or '\n' ? ' ' : ch;
                    if (c != ' ' || sb.Length == 0 || sb[^1] != ' ')
                        sb.Append(c);
                }
            }
            else if (node is XElement child)
            {
                if (child.Name == Text + "s" || child.Name == Text + "tab" || child.Name == Text + "line-break")
                    Mark();
                if (child.Name == Text + "s")
                {
                    var spaces = Math.Min(Repeat(child, Text + "c"), MaxSpaces);
                    Spend(spaces);
                    sb.Append(' ', spaces);
                }
                else if (child.Name == Text + "tab")
                    sb.Append('\t');
                else if (child.Name == Text + "line-break")
                    sb.Append('\n');
                else if (child.Name == Text + "span" && (string?)child.Attribute(Text + "style-name") is { } span && spans.Count < 20)
                {
                    spans.Add(span);
                    Inline(child, sb, marks, spans, styleName);
                    spans.RemoveAt(spans.Count - 1);
                }
                else if (child.Name != Office + "annotation" && child.Name != Text + "note")
                    Inline(child, sb, marks, spans, styleName);
            }
        }
    }

    private static int Repeat(XElement element, XName attribute) =>
        int.TryParse((string?)element.Attribute(attribute), out var count) && count > 0 ? count : 1;

    /// <summary>Counts <paramref name="characters"/> of cell text against the workbook's total.</summary>
    private void Spend(long characters)
    {
        _textLeft -= characters;
        if (_textLeft < 0)
            throw new ConversionRefusedException("error.document_too_large", $"the cell text is over {MaxTextCharacters:N0} characters");
    }
}
