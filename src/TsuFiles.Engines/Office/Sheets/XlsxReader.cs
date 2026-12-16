// XLSX (SpreadsheetML) → Workbook, read directly (no Excel, no LibreOffice): cell values formatted the way Excel
// shows them (number formats through ExcelNumberFormat, MIT), fonts, fills, borders, alignment, merged cells,
// column widths, custom row heights, hidden rows / columns / sheets and frozen header rows.
// Charts, pictures and conditional formatting are not read.

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using TsuFiles.Engines.Office.Ooxml;

namespace TsuFiles.Engines.Office.Sheets;

internal sealed class XlsxReader
{
    private static readonly XNamespace S = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

    /// <summary>Days between the 1900 and 1904 date systems (1 January 1904 is serial 1462 in the 1900 system).</summary>
    private const double Date1904Offset = 1462;

    private readonly OpcPackage _package;
    private readonly List<(string Text, IReadOnlyList<CellRun>? Runs)> _sharedStrings = [];
    private readonly List<(CellStyle Style, string Format)> _cellFormats = [];
    private NumberFormatter _formatter = new();
    private bool _date1904;
    private OoxmlColors? _colors;

    private XlsxReader(OpcPackage package) => _package = package;

    /// <summary>Reads every visible sheet of <paramref name="path"/>.</summary>
    public static Workbook Read(string path)
    {
        using var package = new OpcPackage(path);
        return new XlsxReader(package).ReadWorkbook();
    }

    private Workbook ReadWorkbook()
    {
        var workbookPath = _package.MainPartPath ?? "xl/workbook.xml";
        var workbook = _package.Part(workbookPath)?.Root ?? throw new InvalidDataException("The file is not an Excel workbook (no xl/workbook.xml).");
        _date1904 = (string?)workbook.Element(S + "workbookPr")?.Attribute("date1904") is "1" or "true";
        _formatter = new NumberFormatter(_date1904);

        var colors = OoxmlColors.FromTheme(_package.TargetOfType(workbookPath, "/theme") is { } theme ? _package.Part(theme) : null);
        _colors = colors;
        if (_package.TargetOfType(workbookPath, "/sharedStrings") is { } shared)
            ReadSharedStrings(_package.Part(shared));
        if (_package.TargetOfType(workbookPath, "/styles") is { } styles)
            ReadStyles(_package.Part(styles), colors);

        // Print titles are a defined name per sheet, by the sheet's position (hidden sheets count).
        var titles = new Dictionary<int, (int, int)>();
        foreach (var name in workbook.Element(S + "definedNames")?.Elements(S + "definedName") ?? [])
        {
            if ((string?)name.Attribute("name") == "_xlnm.Print_Titles" && int.TryParse((string?)name.Attribute("localSheetId"), out var id)
                && PrintTitleRows(name.Value) is { } rows)
                titles[id] = rows;
        }

        var result = new Workbook();
        var index = -1;
        foreach (var sheet in workbook.Element(S + "sheets")?.Elements(S + "sheet") ?? [])
        {
            index++;
            if ((string?)sheet.Attribute("state") is "hidden" or "veryHidden")
                continue;
            var target = _package.Target(workbookPath, (string?)sheet.Attribute(R + "id"));
            if (target is null || _package.Part(target)?.Root is not { } xml || xml.Name != S + "worksheet")
                continue; // chart sheets and dialog sheets have no cells
            var read = ReadSheet((string?)sheet.Attribute("name") ?? "Sheet", xml);
            if (titles.TryGetValue(index, out var titleRows))
                read.TitleRows = titleRows;
            result.Sheets.Add(read);
        }
        return result;
    }

    /// <summary>
    /// The 0-based rows of a print titles reference: <c>'Bill of quantities'!$3:$4</c>, also next to repeated columns
    /// (<c>Sheet1!$A:$B,Sheet1!$1:$2</c>); null when it repeats columns only.
    /// </summary>
    internal static (int First, int Last)? PrintTitleRows(string reference)
    {
        foreach (var part in reference.Split(','))
        {
            var match = PrintTitleRowsPattern.Match(part[(part.LastIndexOf('!') + 1)..].Trim());
            if (match.Success && int.TryParse(match.Groups[1].Value, out var first) && int.TryParse(match.Groups[2].Value, out var last)
                && first >= 1 && last >= first)
                return (first - 1, last - 1);
        }
        return null;
    }

    private static readonly Regex PrintTitleRowsPattern = new(@"^\$?(\d+):\$?(\d+)$", RegexOptions.CultureInvariant);

    private void ReadSharedStrings(XDocument? xml)
    {
        foreach (var item in xml?.Root?.Elements(S + "si") ?? [])
            _sharedStrings.Add(RichText(item));
    }

    /// <summary>
    /// Text of a shared or inline string: plain &lt;t&gt; or rich text runs; phonetic hints skipped. Runs come back
    /// only when one of them has a font of its own (&lt;rPr&gt;): a run without one is in the cell's font.
    /// </summary>
    private (string Text, IReadOnlyList<CellRun>? Runs) RichText(XElement item)
    {
        if (item.Element(S + "t") is { } plain)
            return (plain.Value, null);
        var runs = new List<CellRun>();
        foreach (var run in item.Elements(S + "r"))
            runs.Add(new CellRun(run.Element(S + "t")?.Value ?? "", run.Element(S + "rPr") is { } rPr ? RunFont(rPr) : null));
        var text = string.Concat(runs.Select(r => r.Text));
        return (text, runs.Any(r => r.Font is not null) ? runs : null);
    }

    /// <summary>
    /// A run's font. &lt;rPr&gt; is a whole font, as &lt;font&gt; in styles.xml: what it leaves out is off (no
    /// &lt;b/&gt; = not bold), and only its size, name and colour fall back to the cell's when missing.
    /// </summary>
    private CellStyle RunFont(XElement rPr) => new()
    {
        Bold = On(rPr.Element(S + "b")),
        Italic = On(rPr.Element(S + "i")),
        Underline = rPr.Element(S + "u") is { } u && (string?)u.Attribute("val") != "none",
        Strike = On(rPr.Element(S + "strike")),
        FontSize = double.TryParse((string?)rPr.Element(S + "sz")?.Attribute("val"), NumberStyles.Float, CultureInfo.InvariantCulture, out var size) ? size : null,
        FontName = (string?)rPr.Element(S + "rFont")?.Attribute("val") is { Length: > 0 } name ? name.Trim() : null,
        Color = _colors?.Spreadsheet(rPr.Element(S + "color")),
    };

    // ───────────────────────── Styles ─────────────────────────

    private void ReadStyles(XDocument? xml, OoxmlColors colors)
    {
        var root = xml?.Root;
        if (root is null)
            return;
        var formats = root.Element(S + "numFmts")?.Elements(S + "numFmt")
            .Where(f => int.TryParse((string?)f.Attribute("numFmtId"), out _))
            .ToDictionary(f => int.Parse((string)f.Attribute("numFmtId")!, CultureInfo.InvariantCulture), f => (string?)f.Attribute("formatCode") ?? "General")
            ?? [];

        var fonts = (root.Element(S + "fonts")?.Elements(S + "font") ?? []).Select(f => new
        {
            Bold = On(f.Element(S + "b")),
            Italic = On(f.Element(S + "i")),
            Underline = f.Element(S + "u") is { } u && (string?)u.Attribute("val") != "none",
            Strike = On(f.Element(S + "strike")),
            Size = double.TryParse((string?)f.Element(S + "sz")?.Attribute("val"), NumberStyles.Float, CultureInfo.InvariantCulture, out var size) ? size : (double?)null,
            Color = colors.Spreadsheet(f.Element(S + "color")),
            Name = (string?)f.Element(S + "name")?.Attribute("val") is { Length: > 0 } name ? name.Trim() : null,
        }).ToList();

        var fills = (root.Element(S + "fills")?.Elements(S + "fill") ?? []).Select(f =>
        {
            var pattern = f.Element(S + "patternFill");
            var type = (string?)pattern?.Attribute("patternType");
            return type is null or "none" or "gray125" ? null
                : colors.Spreadsheet(pattern!.Element(S + "fgColor")) ?? colors.Spreadsheet(pattern.Element(S + "bgColor"));
        }).ToList();

        CellBorder Side(XElement? side) => side is null || (string?)side.Attribute("style") is not { } style
            ? CellBorder.None
            : new CellBorder(style, colors.Spreadsheet(side.Element(S + "color")));
        var borders = (root.Element(S + "borders")?.Elements(S + "border") ?? []).Select(b => (
            Left: Side(b.Element(S + "left") ?? b.Element(S + "start")),
            Right: Side(b.Element(S + "right") ?? b.Element(S + "end")),
            Top: Side(b.Element(S + "top")),
            Bottom: Side(b.Element(S + "bottom")))).ToList();

        foreach (var xf in root.Element(S + "cellXfs")?.Elements(S + "xf") ?? [])
        {
            var font = Index(xf, "fontId") is var fi && fi < fonts.Count ? fonts[fi] : null;
            var fill = Index(xf, "fillId") is var fl && fl < fills.Count ? fills[fl] : null;
            var border = Index(xf, "borderId") is var bi && bi < borders.Count ? borders[bi] : (CellBorder.None, CellBorder.None, CellBorder.None, CellBorder.None);
            var alignment = xf.Element(S + "alignment");
            var style = new CellStyle
            {
                Bold = font?.Bold ?? false,
                Italic = font?.Italic ?? false,
                Underline = font?.Underline ?? false,
                Strike = font?.Strike ?? false,
                FontSize = font?.Size,
                FontName = font?.Name,
                Color = font?.Color,
                Fill = fill,
                Align = (string?)alignment?.Attribute("horizontal") switch
                {
                    "left" => CellAlign.Left,
                    "center" or "centerContinuous" => CellAlign.Center,
                    "right" => CellAlign.Right,
                    _ => CellAlign.General,
                },
                VerticalAlign = (string?)alignment?.Attribute("vertical") switch
                {
                    "top" => CellVerticalAlign.Top,
                    "center" => CellVerticalAlign.Center,
                    _ => CellVerticalAlign.Bottom,
                },
                Wrap = On(alignment?.Attribute("wrapText")),
                Left = border.Item1,
                Right = border.Item2,
                Top = border.Item3,
                Bottom = border.Item4,
            };
            var formatId = Index(xf, "numFmtId");
            _cellFormats.Add((style, formats.GetValueOrDefault(formatId) ?? NumberFormatter.BuiltInFormats.GetValueOrDefault(formatId, "General")));
        }
    }

    private static int Index(XElement element, string attribute) =>
        int.TryParse((string?)element.Attribute(attribute), out var value) && value >= 0 ? value : 0;

    /// <summary>A boolean element or attribute: present without val, or val="1"/"true".</summary>
    private static bool On(XObject? node) => node switch
    {
        XElement element => (string?)element.Attribute("val") is null or "1" or "true",
        XAttribute attribute => attribute.Value is "1" or "true",
        _ => false,
    };

    // ───────────────────────── Sheets ─────────────────────────

    private Worksheet ReadSheet(string name, XElement xml)
    {
        var sheet = new Worksheet(name);
        if (double.TryParse((string?)xml.Element(S + "sheetFormatPr")?.Attribute("defaultColWidth"), NumberStyles.Float, CultureInfo.InvariantCulture, out var defaultWidth))
            sheet.DefaultColumnWidth = defaultWidth;

        var pane = xml.Element(S + "sheetViews")?.Elements(S + "sheetView").FirstOrDefault()?.Element(S + "pane");
        if ((string?)pane?.Attribute("state") is "frozen" or "frozenSplit" && double.TryParse((string?)pane.Attribute("ySplit"), NumberStyles.Float, CultureInfo.InvariantCulture, out var frozen))
            sheet.FrozenRows = (int)frozen;

        foreach (var col in xml.Element(S + "cols")?.Elements(S + "col") ?? [])
        {
            var min = Index(col, "min");
            var max = Math.Min(Index(col, "max"), min + 16384);
            var hasWidth = double.TryParse((string?)col.Attribute("width"), NumberStyles.Float, CultureInfo.InvariantCulture, out var width);
            for (var c = min; c <= max && c > 0; c++)
            {
                if (hasWidth)
                    sheet.ColumnWidths[c - 1] = width;
                if (On(col.Attribute("hidden")) || hasWidth && width == 0)
                    sheet.HiddenColumns.Add(c - 1);
            }
        }

        var nextRow = 0;
        foreach (var row in xml.Element(S + "sheetData")?.Elements(S + "row") ?? [])
        {
            var r = int.TryParse((string?)row.Attribute("r"), out var number) ? number - 1 : nextRow;
            nextRow = r + 1;
            if (r < 0 || r >= CellRange.SheetRows)
                continue;
            if (On(row.Attribute("hidden")))
                sheet.HiddenRows.Add(r);
            if (On(row.Attribute("customHeight")) && double.TryParse((string?)row.Attribute("ht"), NumberStyles.Float, CultureInfo.InvariantCulture, out var height))
                sheet.RowHeights[r] = height;

            var nextColumn = 0;
            foreach (var cell in row.Elements(S + "c"))
            {
                var c = CellRange.TryParseCell((string?)cell.Attribute("r") ?? "", out _, out var column) ? column : nextColumn;
                nextColumn = c + 1;
                var (style, format) = Index(cell, "s") is var s && s < _cellFormats.Count ? _cellFormats[s] : (CellStyle.Default, "General");
                var value = Value(cell, style, format);
                if (value.HasContent && c < CellRange.SheetColumnLimit)
                    sheet.Set(r, c, value);
            }
        }

        foreach (var merge in xml.Element(S + "mergeCells")?.Elements(S + "mergeCell") ?? [])
            if (CellRange.Parse((string?)merge.Attribute("ref")) is { } range && (range.Bottom > range.Top || range.Right > range.Left))
                sheet.Merges.Add(range);

        if (xml.Element(S + "headerFooter") is { } headerFooter)
        {
            sheet.Header = (string?)headerFooter.Element(S + "oddHeader");
            sheet.Footer = (string?)headerFooter.Element(S + "oddFooter");
            sheet.DifferentFirst = On(headerFooter.Attribute("differentFirst"));
            sheet.FirstHeader = (string?)headerFooter.Element(S + "firstHeader");
            sheet.FirstFooter = (string?)headerFooter.Element(S + "firstFooter");
        }
        // Excel writes both on every sheet it saves; a file without them (another app) keeps the grid unprinted too.
        sheet.PrintGridLines = On(xml.Element(S + "printOptions")?.Attribute("gridLines"));
        if (xml.Element(S + "pageMargins") is { } margins)
        {
            double Inches(string name, double fallback) =>
                double.TryParse((string?)margins.Attribute(name), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : fallback;
            var normal = PageMargins.Normal;
            sheet.Margins = new PageMargins(Inches("left", normal.Left), Inches("right", normal.Right), Inches("top", normal.Top),
                Inches("bottom", normal.Bottom), Inches("header", normal.Header), Inches("footer", normal.Footer)).Sane();
        }
        if (xml.Element(S + "pageSetup") is { } setup)
        {
            if (On(setup.Attribute("useFirstPageNumber"))
                && int.TryParse((string?)setup.Attribute("firstPageNumber"), out var firstPage) && firstPage is > 0 and < 100000)
                sheet.FirstPageNumber = firstPage;
            sheet.Landscape = (string?)setup.Attribute("orientation") == "landscape";
            // "Fit to" pages wins over the percentage, which Excel then keeps only for the dialog.
            var fitted = On(xml.Element(S + "sheetPr")?.Element(S + "pageSetUpPr")?.Attribute("fitToPage"));
            if (!fitted && int.TryParse((string?)setup.Attribute("scale"), out var percent) && percent is >= 10 and <= 400 and not 100)
                sheet.PrintScale = percent;
        }

        // <brk id="20"/>: the break is above 0-based row 20, which starts the next page.
        foreach (var brk in xml.Element(S + "rowBreaks")?.Elements(S + "brk") ?? [])
            if (int.TryParse((string?)brk.Attribute("id"), out var breakRow) && breakRow > 0)
                sheet.RowBreaks.Add(breakRow);
        return sheet;
    }

    /// <summary>
    /// The displayed text of a cell, and for numbers (dates included) and booleans the value behind it. Dates in a
    /// 1904-based workbook are moved to the 1900 date system, so the value means the same in every workbook.
    /// </summary>
    private SheetCell Value(XElement cell, CellStyle style, string format)
    {
        var type = (string?)cell.Attribute("t") ?? "n";
        var raw = cell.Element(S + "v")?.Value;
        switch (type)
        {
            case "s":
                var shared = int.TryParse(raw, out var index) && index >= 0 && index < _sharedStrings.Count ? _sharedStrings[index] : ("", null);
                return new SheetCell(shared.Text, style) { Runs = shared.Runs };
            case "inlineStr":
                var inline = cell.Element(S + "is") is { } isElement ? RichText(isElement) : (raw ?? "", null);
                return new SheetCell(inline.Text, style) { Runs = inline.Runs };
            case "str":
            case "e":
                return new SheetCell(raw ?? "", style);
            case "b":
                var on = raw is "1" or "true";
                return new SheetCell(on ? "TRUE" : "FALSE", style) { Value = on ? 1 : 0, IsBoolean = true };
            case "d":
                return DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
                    ? Number(NumberFormatter.ToSerial(date) - (_date1904 ? Date1904Offset : 0), style, format)
                    : new SheetCell(raw ?? "", style);
            default:
                return double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
                    ? Number(number, style, format)
                    : new SheetCell(raw ?? "", style);
        }
    }

    /// <param name="value">The stored number, in the workbook's own date system.</param>
    private SheetCell Number(double value, CellStyle style, string format) => new(_formatter.Format(value, format), style, IsNumber: true)
    {
        Value = _date1904 && _formatter.IsDate(format) ? value + Date1904Offset : value,
        NumberFormat = NumberFormatter.IsGeneral(format) ? null : format,
    };
}
