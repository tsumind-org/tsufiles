// Workbook → HDocument: every non-empty sheet becomes a section with one table, so XLSX / CSV → HWPX works directly
// and XLSX / CSV → PDF goes through the HWPX writer and rhwp, without Excel or LibreOffice.
//
// Layout choices, following the file's Page Setup where it has one: A4 with its margins (else narrow 8 mm ones),
// landscape when Page Setup asks for it or the columns are much wider than a portrait page, columns (and text) scaled
// down to fit the width like "Fit all columns on one page" (or to Page Setup's smaller "Adjust to n %"), a light grey
// grid where cells have no border only when Page Setup prints gridlines or the file has no print settings (CSV), the
// rows to repeat at the top (or frozen top rows) on every page, the page header and footer.
// Numbers show Vietnamese separators ("2.370", "3,0"), as Excel prints them on a vi-VN Windows (ADR-0013).

using TsuFiles.Engines.Office.Sheets;

namespace TsuFiles.Engines.Hwp.Hwpx;

internal static class SheetDocument
{
    /// <summary>The formats DocumentReaders reads into a document through <see cref="Build"/>.</summary>
    public static readonly IReadOnlySet<string> SourceFormats =
        new HashSet<string>(["xlsx", "xlsm", "xltx", "csv", "tsv", "xls", "xlt", "ods"], StringComparer.OrdinalIgnoreCase);

    /// <summary>Largest table written; bigger sheets are cut with a note (a PDF of 100 000 rows helps nobody).</summary>
    private const int MaxRows = 5000;
    private const int MaxColumns = 60;

    private const int A4Short = 59528;
    private const int A4Long = 84188;
    private const int Margin = 2268;          // 8 mm
    private const double DefaultFontSize = 11; // Excel's default (Calibri / 맑은 고딕 11 pt)

    private static readonly HBorder GridLine = new(HBorderStyle.Solid, 0.1, "#D9D9D9");

    /// <summary>The East Asian font of the HWPX template, which Korean, Chinese and Japanese cells keep.</summary>
    private const string EastAsianDefault = "맑은 고딕";

    /// <summary>
    /// The cell's own font in every language slot: rhwp draws Vietnamese letters beyond Latin-1 from LATIN and
    /// Cyrillic or Greek from HANGUL, and the template's 맑은 고딕 drew them all (Excel draws them in the cell's font).
    /// A cell with Hangul, Han or kana in a Latin font keeps the template's East Asian font for those, as Excel draws
    /// them with an East Asian font too; RhwpFonts swaps it for a Chinese or Japanese one where needed.
    /// </summary>
    internal static (string? Font, string? EastAsian) Fonts(string? fontName, string text)
    {
        if (fontName is null)
            return (null, null);
        var eastAsian = RhwpFonts.Language(text) != "" && !RhwpFonts.IsEastAsian(fontName) ? EastAsianDefault : null;
        return (fontName, eastAsian);
    }

    private static readonly NumberFormatter Invariant = new();
    private static readonly NumberFormatter Vietnamese = new(culture: NumberFormatter.Vietnamese);

    /// <summary>
    /// What a person reads in the cell: a number in the reader's own text ("2,370.5" under "#,##0.0") with
    /// Vietnamese separators ("2.370,5"). Text a file brought along (an ODS cell, a CSV field like "3.0"), rich text
    /// and TRUE / FALSE stay as they are.
    /// </summary>
    internal static string Shown(SheetCell cell)
    {
        if (cell is not { IsNumber: true, Value: { } value, IsBoolean: false, Runs: null }
            || Invariant.Format(value, cell.NumberFormat) != cell.Text)
            return cell.Text;
        return Vietnamese.Format(value, cell.NumberFormat);
    }

    public static HDocument Build(Workbook book)
    {
        var document = new HDocument();
        var sheets = book.Sheets.Where(s => s.PrintRange() is not null).ToList();
        foreach (var sheet in sheets)
            document.Sections.Add(Section(sheet, withTitle: sheets.Count > 1));
        if (document.Sections.Count == 0)
        {
            var empty = new HSection();
            empty.Blocks.Add(new HParagraph());
            document.Sections.Add(empty);
        }
        return document;
    }

    private static HSection Section(Worksheet sheet, bool withTitle)
    {
        var range = sheet.PrintRange()!.Value;
        var rows = Enumerable.Range(range.Top, range.Bottom - range.Top + 1).Where(r => !sheet.HiddenRows.Contains(r)).ToList();
        var columns = Enumerable.Range(range.Left, range.Right - range.Left + 1).Where(c => !sheet.HiddenColumns.Contains(c)).ToList();
        var cutRows = rows.Count > MaxRows;
        var cutColumns = columns.Count > MaxColumns;
        rows = rows.Take(MaxRows).ToList();
        columns = columns.Take(MaxColumns).ToList();

        // Excel widths count digits of Calibri 11 (7 px each + 5 px padding). The 한글 fonts that render the table have
        // wider digits, so a character gets 8 px plus room for the cell margins; 75 HWPUNIT per pixel.
        var widths = columns.Select(c => (int)Math.Round((sheet.ColumnWidth(c) * 8 + 10) * 75)).ToArray();
        var total = Math.Max(1, widths.Sum());
        var portrait = Page(sheet, landscape: false);
        var page = sheet.Landscape || total > portrait.TextWidth ? Page(sheet, landscape: true) : portrait;
        // Excel's "Adjust to n %" below 100 shrinks the sheet as it asks, down to the half size text keeps anyway (a
        // stray 10 % would leave text twice its columns' width); above 100 it would push columns off the page.
        var asked = Math.Clamp((sheet.PrintScale ?? 100) / 100.0, 0.5, 1.0);
        var scale = Math.Min(asked, (double)page.TextWidth / total);
        var fontScale = Math.Max(0.5, scale);

        var section = new HSection { Page = page, StartPageNumber = sheet.FirstPageNumber };
        HeadersAndFooters(sheet, section, fontScale, DateTime.Now);
        if (withTitle)
        {
            var title = new HParagraph { Format = new HParaFormat(After: 400), MarkFormat = new HCharFormat(Size: 1300) };
            title.Inlines.Add(new HText(sheet.Name, new HCharFormat(Bold: true, Size: 1300)));
            section.Blocks.Add(title);
        }

        // Page breaks set in Excel start a new table on a new page; the rows to repeat at the top (Print Titles, else
        // frozen header rows) repeat at its top. Rows above print titles (a document title) come once, before them.
        var titles = sheet.TitleRows ?? (sheet.FrozenRows is > 0 and <= 5 ? (0, sheet.FrozenRows - 1) : null);
        var headerRows = titles is { } t ? rows.Where(r => r >= t.First && r <= t.Last).ToHashSet() : [];
        var lead = titles is { } above ? rows.Where(r => r < above.First).ToList() : [];
        var header = rows.Where(headerRows.Contains).ToList();
        var body = rows.Where(r => !headerRows.Contains(r) && (titles is not { } u || r > u.Last)).ToList();
        if (lead.Count > 0)
            section.Blocks.Add(Table(sheet, lead, columns, [], fontScale, widths.Select(w => Math.Max(300, (int)(w * scale))).ToArray()));
        var pages = new List<List<int>> { new(header) };
        var previous = -1;
        foreach (var r in body)
        {
            // A break above a hidden row still counts: the next visible row starts the page.
            if (pages[^1].Count > header.Count && sheet.RowBreaks.GetViewBetween(previous + 1, r).Count > 0)
                pages.Add(new List<int>(header));
            pages[^1].Add(r);
            previous = r;
        }
        for (var i = 0; i < pages.Count; i++)
        {
            var table = Table(sheet, pages[i], columns, headerRows, fontScale, widths.Select(w => Math.Max(300, (int)(w * scale))).ToArray());
            table.PageBreakBefore = i > 0;
            section.Blocks.Add(table);
        }

        if (cutRows || cutColumns)
        {
            var note = new HParagraph();
            note.Inlines.Add(new HText(
                $"… {sheet.Name}: {(cutRows ? $"first {MaxRows} rows" : "")}{(cutRows && cutColumns ? ", " : "")}{(cutColumns ? $"first {MaxColumns} columns" : "")} shown",
                new HCharFormat(Italic: true, Size: 900, Color: "#808080")));
            section.Blocks.Add(note);
        }
        return section;
    }

    /// <summary>
    /// An A4 page with the sheet's margins (Page Setup → Margins), else narrow 8 mm ones. HPage measures from the paper
    /// edge to the header (Top) and the header's height on top of it, where Excel gives both from the edge.
    /// </summary>
    private static HPage Page(Worksheet sheet, bool landscape)
    {
        var (width, height) = landscape ? (A4Long, A4Short) : (A4Short, A4Long);
        if (sheet.Margins is not { } inches)
            return new HPage(width, height, Margin, Margin, Margin / 2, Margin / 2, Margin / 2, Margin / 2, 0);
        static int Units(double value) => (int)Math.Round(value * 7200);
        // Left and right leave at least a third of the paper to the table, whatever the file says.
        var side = Math.Min(Units(inches.Left) + Units(inches.Right), width * 2 / 3);
        var left = Units(inches.Left + inches.Right) == 0 ? 0 : (int)((long)side * Units(inches.Left) / Units(inches.Left + inches.Right));
        var top = Math.Min(Units(inches.Header), Units(inches.Top));
        var bottom = Math.Min(Units(inches.Footer), Units(inches.Bottom));
        return new HPage(width, height, left, side - left, top, bottom, Units(inches.Top) - top, Units(inches.Bottom) - bottom, 0);
    }

    /// <summary>
    /// The sheet's page header and footer (Excel's Page Layout → Header/Footer), each with room for a line of it between
    /// its margin and the table.
    /// </summary>
    internal static void HeadersAndFooters(Worksheet sheet, HSection section, double fontScale, DateTime now)
    {
        var page = section.Page!;
        var font = sheet.Rows.Values.SelectMany(r => r.Values).Where(c => c.Text.Length > 0 && c.Style.FontName is not null)
            .GroupBy(c => c.Style.FontName!).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => g.Key).FirstOrDefault();
        HBlock? Make(string? code) => SheetHeaderFooter.Block(code, sheet.Name, font, fontScale, page.TextWidth, now);

        if (Make(sheet.Header) is { } header)
        {
            var block = new HHeaderFooter(HPageType.Both);
            block.Blocks.Add(header);
            section.Headers.Add(block);
            page = page with { Header = Math.Max(page.Header, Line(header)) };
        }
        if (Make(sheet.Footer) is { } footer)
        {
            var block = new HHeaderFooter(HPageType.Both);
            block.Blocks.Add(footer);
            section.Footers.Add(block);
            page = page with { Footer = Math.Max(page.Footer, Line(footer)) };
        }
        if (sheet.DifferentFirst)
        {
            // The first page has a header (or footer) of its own; HSection keeps a first header, and can only hide the footer.
            if (Make(sheet.FirstHeader) is { } first)
                section.FirstPageHeader = [first];
            else
                section.HideFirstHeader = section.Headers.Count > 0;
            section.HideFirstFooter = section.Footers.Count > 0 && Make(sheet.FirstFooter) is null;
        }
        section.Page = page;

        // A line of the block's largest text: 1.6 times its size (HWPUNIT and 1/100 pt are the same unit).
        static int Line(HBlock block) =>
            (int)(1.6 * (Paragraphs(block).SelectMany(p => p.Inlines)
                .Select(i => i switch { HText t => t.Format.Size, HField f => f.Format.Size, _ => null })
                .Max() ?? (int)(DefaultFontSize * 100)));
        static IEnumerable<HParagraph> Paragraphs(HBlock block) => block switch
        {
            HParagraph paragraph => [paragraph],
            HTable table => table.Rows.SelectMany(r => r.Cells).SelectMany(c => c.Blocks).OfType<HParagraph>(),
            _ => [],
        };
    }

    /// <summary>One table of the given rows (one printed page or more), merged areas cut at its first and last row.</summary>
    private static HTable Table(Worksheet sheet, List<int> rows, List<int> columns, HashSet<int> headerRows, double fontScale, int[] widths)
    {
        var table = new HTable
        {
            ColumnCount = columns.Count,
            ColumnWidths = widths,
            CellMargin = new HInsets(141, 141, 57, 57),
            Borders = new HBorders(Grid(sheet), Grid(sheet), Grid(sheet), Grid(sheet)),
        };
        var columnIndex = columns.Select((c, i) => (c, i)).ToDictionary(p => p.c, p => p.i);

        // Merged areas: the top-left visible cell spans the visible rows and columns of the area; the rest are skipped.
        var anchors = new Dictionary<(int, int), (int RowSpan, int ColSpan)>();
        var covered = new HashSet<(int, int)>();
        foreach (var merge in sheet.Merges)
        {
            var mergeRows = rows.Where(r => r >= merge.Top && r <= merge.Bottom).ToList();
            var mergeColumns = columns.Where(c => c >= merge.Left && c <= merge.Right).ToList();
            if (mergeRows.Count == 0 || mergeColumns.Count == 0)
                continue;
            anchors[(mergeRows[0], mergeColumns[0])] = (mergeRows.Count, mergeColumns.Count);
            foreach (var r in mergeRows)
                foreach (var c in mergeColumns)
                    if (r != mergeRows[0] || c != mergeColumns[0])
                        covered.Add((r, c));
        }

        foreach (var r in rows)
        {
            var row = new HRow
            {
                Header = headerRows.Contains(r),
                Height = sheet.RowHeights.TryGetValue(r, out var points) ? (int)(points * 100 * fontScale) : null,
            };
            foreach (var c in columns)
            {
                if (covered.Contains((r, c)))
                    continue;
                var (rowSpan, colSpan) = anchors.GetValueOrDefault((r, c), (1, 1));
                row.Cells.Add(Cell(sheet, r, c, rowSpan, colSpan, columnIndex[c], fontScale));
            }
            table.Rows.Add(row);
        }
        return table;
    }

    private static HCell Cell(Worksheet sheet, int r, int c, int rowSpan, int colSpan, int column, double fontScale)
    {
        var value = sheet.Get(r, c);
        var style = value?.Style ?? CellStyle.Default;
        var size = Size(style.FontSize, fontScale);
        var align = style.Align switch
        {
            CellAlign.Center => HAlign.Center,
            CellAlign.Right => HAlign.Right,
            CellAlign.Left => HAlign.Left,
            _ => value?.IsNumber == true ? HAlign.Right : HAlign.Left,
        };
        var paragraph = new HParagraph { Format = new HParaFormat(Align: align), MarkFormat = new HCharFormat(Size: size) };
        // A rich text cell keeps each run's font ("(Kèm theo Công văn…)" in italic under a bold title); a run
        // without a font of its own is in the cell's.
        var runs = value?.Runs ?? [new CellRun(value is null ? "" : Shown(value), null)];
        var linePercent = 0.0;
        foreach (var run in runs)
        {
            var format = Format(run.Font is { } font ? font with
            {
                FontSize = font.FontSize ?? style.FontSize,
                FontName = font.FontName ?? style.FontName,
                Color = font.Color ?? style.Color,
            } : style, run.Text, fontScale);
            linePercent = Math.Max(linePercent, FontLineHeights.Percent(format.Font));
            var lines = run.Text.Replace("\r\n", "\n").Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                if (i > 0)
                    paragraph.Inlines.Add(new HLineBreak(format));
                if (lines[i].Length > 0)
                    paragraph.Inlines.Add(new HText(lines[i], format));
            }
        }

        // Lines in a cell are as high as the font's natural line (115% of the size in Times New Roman), not 한글's 160%:
        // a wrapped cell came out a third taller than in Excel and rows without a set height grew with it.
        paragraph.Format = paragraph.Format with { LineSpacing = new HLineSpacing(HLineSpacingKind.Percent, (int)Math.Round(linePercent)) };

        var cell = new HCell
        {
            Column = column,
            RowSpan = rowSpan,
            ColSpan = colSpan,
            Fill = style.Fill,
            VerticalAlign = style.VerticalAlign switch
            {
                CellVerticalAlign.Top => HVerticalAlign.Top,
                CellVerticalAlign.Center => HVerticalAlign.Center,
                _ => HVerticalAlign.Bottom,
            },
            // A border drawn by the neighbour counts too: in Excel both cells share the line.
            Borders = new HBorders(
                Border(style.Left, sheet.Get(r, c - 1)?.Style.Right, Grid(sheet)),
                Border(style.Right, sheet.Get(r, c + colSpan)?.Style.Left, Grid(sheet)),
                Border(style.Top, sheet.Get(r - 1, c)?.Style.Bottom, Grid(sheet)),
                Border(style.Bottom, sheet.Get(r + rowSpan, c)?.Style.Top, Grid(sheet))),
        };
        cell.Blocks.Add(paragraph);
        return cell;
    }

    private static int Size(double? points, double fontScale) => (int)Math.Round((points ?? DefaultFontSize) * 100 * fontScale);

    private static HCharFormat Format(CellStyle style, string text, double fontScale)
    {
        var (font, eastAsianFont) = Fonts(style.FontName, text);
        return new HCharFormat(
            Font: font,
            EastAsianFont: eastAsianFont,
            Bold: style.Bold ? true : null,
            Italic: style.Italic ? true : null,
            Underline: style.Underline ? true : null,
            Strike: style.Strike ? true : null,
            Size: Size(style.FontSize, fontScale),
            Color: style.Color is null or "#000000" ? null : style.Color);
    }

    /// <summary>
    /// What a side without a border of its own prints: the light grid when Page Setup prints gridlines or the file has
    /// no print settings (CSV), else nothing, as Excel and Calc print by default.
    /// </summary>
    private static HBorder Grid(Worksheet sheet) => sheet.PrintGridLines == false ? HBorder.None : GridLine;

    private static HBorder Border(CellBorder own, CellBorder? neighbour, HBorder grid)
    {
        var side = own.IsVisible ? own : neighbour is { IsVisible: true } other ? other : CellBorder.None;
        if (!side.IsVisible)
            return grid;
        var color = side.Color ?? "#000000";
        return side.Style switch
        {
            "hair" => new HBorder(HBorderStyle.Solid, 0.1, color),
            "medium" => new HBorder(HBorderStyle.Solid, 0.4, color),
            "thick" => new HBorder(HBorderStyle.Solid, 0.7, color),
            "double" => new HBorder(HBorderStyle.Double, 0.5, color),
            "dotted" => new HBorder(HBorderStyle.Dot, 0.12, color),
            "dashed" or "mediumDashed" => new HBorder(HBorderStyle.Dash, side.Style == "dashed" ? 0.12 : 0.4, color),
            "dashDot" or "dashDotDot" or "mediumDashDot" or "mediumDashDotDot" or "slantDashDot" => new HBorder(HBorderStyle.DashDot, 0.12, color),
            _ => new HBorder(HBorderStyle.Solid, 0.12, color),
        };
    }
}
