// Ruled tables for PdfDocumentReader: tables drawn with lines become real tables (PDF → DOCX, HWPX, ...).
//
// The page's vector paths give the rules: stroked straight lines and rectangle edges, and thin filled rectangles
// (thick rules are often drawn that way). Rules on one line are joined, rules that touch each other form a grid,
// and the grid's lines are the column and row edges. A unit of the grid without a rule between it and its neighbour
// is merged with it (a spanned cell). Words go into the cell under their centre; each cell's text is read like the
// page (lines, paragraphs, alignment within the cell), and cell borders, shading and row heights come from the PDF.
// Pictures lying in a cell go into it too (#1082), between its paragraphs from top to bottom as in the PDF, shrunk to
// the cell's width when they are wider.
//
// Conservative on purpose: a grid needs 2 rows and 2 columns, merged cells must be rectangles, text must sit in the
// cells (a rule through a word means a chart or a strike-through, not a table; only a few words may run on past
// their cell's right rule, as long spreadsheet text does) and at least two cells hold text.
// Anything else stays text in reading order as before. Tables without rules (aligned by white space only) are not
// detected; a table running over several pages becomes one table per page.

using TsuFiles.Engines.Hwp.Hwpx;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Graphics;

namespace TsuFiles.Engines.Pdf;

internal sealed partial class PdfDocumentReader
{
    /// <summary>Space (points) above and below the text in a cell of a table read from a PDF.</summary>
    private const double CellMarginY = 1;

    /// <summary>Thickest line (points) still taken for a rule; thicker filled rectangles are shading.</summary>
    private const double MaxRuleThickness = 4;

    /// <summary>Shortest rule (points): shorter strokes are glyph parts, ticks and bullets.</summary>
    private const double MinRuleLength = 4;

    /// <summary>Rules this close (points) across their direction lie on one line.</summary>
    private const double SameLine = 1.5;

    /// <summary>Gap (points) along a line that still joins two rules, and the reach of a rule to one it touches.</summary>
    private const double RuleGap = 2.5;

    /// <summary>Grid lines this close (points) are one edge (double rules, a frame drawn twice).</summary>
    private const double EdgeTolerance = 3;

    /// <summary>Pages with more line segments than this are drawings (maps, charts), not forms.</summary>
    private const int MaxSegments = 5000;

    /// <summary>A straight rule: horizontal (Position is y, Start..End is x) or vertical (Position is x, Start..End is y).</summary>
    private sealed record Rule(bool Horizontal, double Position, double Start, double End, double Thickness, string Color, bool Dashed)
    {
        public double Length => End - Start;
    }

    /// <summary>A cell of a ruled table: its place in the grid, its box (points) and the words and pictures in it.</summary>
    private sealed class RuledCell(int row, int column, int rowSpan, int columnSpan, PdfRectangle bounds)
    {
        public int Row { get; } = row;
        public int Column { get; } = column;
        public int RowSpan { get; } = rowSpan;
        public int ColumnSpan { get; } = columnSpan;
        public PdfRectangle Bounds { get; } = bounds;
        public List<TextWord> Words { get; } = [];

        /// <summary>Picture items (<see cref="Item.IsPicture"/>) that lie in the cell (<see cref="PlacePictures"/>).</summary>
        public List<Item> Pictures { get; } = [];

        public HBorders Borders { get; set; } = HBorders.Empty;
        public string? Fill { get; set; }
    }

    /// <summary>A table found from the rules of a page.</summary>
    private sealed class RuledTable(PdfRectangle bounds, double[] columns, double[] rows, List<RuledCell> cells)
    {
        public PdfRectangle Bounds { get; } = bounds;

        /// <summary>Column edges left to right (one more than columns).</summary>
        public double[] Columns { get; } = columns;

        /// <summary>Row edges top to bottom (one more than rows).</summary>
        public double[] Rows { get; } = rows;

        public List<RuledCell> Cells { get; } = cells;

        /// <summary>A table without rules made from blocks of text side by side (PdfDocumentReader.LayoutTables).</summary>
        public bool Layout { get; init; }

        /// <summary>Paragraph rules (<see cref="LoneRule"/>) under text in the table's cells.</summary>
        public List<LoneRule> Separators { get; } = [];

        /// <summary>Distance from a cell's left edge to its text in left-aligned cells (the PDF's cell padding).</summary>
        public double Padding { get; set; }

        public string Text => string.Join(' ', Cells.SelectMany(c => c.Words).Select(w => w.Text));
    }

    // ───────────────────────── Rules ─────────────────────────

    /// <summary>
    /// The rules of a page (stroked lines and edges, thin filled rectangles) and the larger filled rectangles that
    /// may be cell shading, placed like the words. Invisible (white, clipping) paths are left out.
    /// </summary>
    private static (List<Rule> Rules, List<(PdfRectangle Bounds, string Color)> Shades) PageRules(IEnumerable<PdfPath> paths)
    {
        var rules = new List<Rule>();
        var shades = new List<(PdfRectangle, string)>();
        var segments = 0;
        foreach (var path in paths)
        {
            if (path.IsClipping || (!path.IsFilled && !path.IsStroked))
                continue;
            var stroke = path.IsStroked ? Color(path.StrokeColor) ?? "#000000" : null;
            var fill = path.IsFilled ? Color(path.FillColor) ?? "#000000" : null;
            var dashed = path.LineDashPattern is { Array.Count: > 0 };
            foreach (var subpath in path)
            {
                var lines = new List<(PdfPoint From, PdfPoint To)>();
                var curved = false;
                PdfPoint? start = null, current = null;
                foreach (var command in subpath.Commands)
                {
                    switch (command)
                    {
                        case PdfSubpath.Move move:
                            start = current = move.Location;
                            break;
                        case PdfSubpath.Line line:
                            lines.Add((line.From, line.To));
                            start ??= line.From;
                            current = line.To;
                            break;
                        case PdfSubpath.BezierCurve curve:
                            curved = true;
                            current = curve.EndPoint;
                            break;
                        case PdfSubpath.Close when start is { } first && current is { } last:
                            lines.Add((last, first));
                            current = first;
                            break;
                    }
                }
                segments += lines.Count;
                if (segments > MaxSegments)
                    return ([], []);

                if (stroke is not null && !IsWhite(stroke))
                {
                    var thickness = Math.Max(0.25, path.LineWidth);
                    foreach (var (from, to) in lines)
                    {
                        if (Math.Abs(from.Y - to.Y) <= 0.5 && Math.Abs(from.X - to.X) >= MinRuleLength)
                            rules.Add(new Rule(true, (from.Y + to.Y) / 2, Math.Min(from.X, to.X), Math.Max(from.X, to.X), thickness, stroke, dashed));
                        else if (Math.Abs(from.X - to.X) <= 0.5 && Math.Abs(from.Y - to.Y) >= MinRuleLength)
                            rules.Add(new Rule(false, (from.X + to.X) / 2, Math.Min(from.Y, to.Y), Math.Max(from.Y, to.Y), thickness, stroke, dashed));
                    }
                }

                // A filled shape of straight, upright edges: a thin one is a rule, a larger one may shade a cell.
                if (fill is null || curved || lines.Count < 3 || IsWhite(fill)
                    || !lines.All(l => Math.Abs(l.From.X - l.To.X) <= 0.5 || Math.Abs(l.From.Y - l.To.Y) <= 0.5))
                    continue;
                var left = lines.Min(l => Math.Min(l.From.X, l.To.X));
                var right = lines.Max(l => Math.Max(l.From.X, l.To.X));
                var bottom = lines.Min(l => Math.Min(l.From.Y, l.To.Y));
                var top = lines.Max(l => Math.Max(l.From.Y, l.To.Y));
                var (width, height) = (right - left, top - bottom);
                if (height <= MaxRuleThickness && width >= MinRuleLength && width > 2 * height)
                    rules.Add(new Rule(true, (top + bottom) / 2, left, right, Math.Max(0.25, height), fill, false));
                else if (width <= MaxRuleThickness && height >= MinRuleLength && height > 2 * width)
                    rules.Add(new Rule(false, (left + right) / 2, bottom, top, Math.Max(0.25, width), fill, false));
                else if (width > MaxRuleThickness && height > MaxRuleThickness)
                    shades.Add((new PdfRectangle(left, bottom, right, top), fill));
            }
        }
        return (JoinRules(rules), shades);
    }

    private static bool IsWhite(string color) =>
        Convert.ToInt32(color[1..3], 16) >= 242 && Convert.ToInt32(color[3..5], 16) >= 242 && Convert.ToInt32(color[5..7], 16) >= 242;

    /// <summary>Rules on one line that overlap or nearly touch become one rule (cells drawn one by one share edges).</summary>
    private static List<Rule> JoinRules(List<Rule> rules)
    {
        var result = new List<Rule>();
        foreach (var direction in rules.GroupBy(r => r.Horizontal))
        {
            var sorted = direction.OrderBy(r => r.Position).ToList();
            for (var i = 0; i < sorted.Count;)
            {
                var j = i + 1;
                while (j < sorted.Count && sorted[j].Position - sorted[j - 1].Position <= SameLine)
                    j++;
                Rule? current = null;
                foreach (var rule in sorted[i..j].OrderBy(r => r.Start))
                {
                    if (current is not null && rule.Start <= current.End + RuleGap)
                    {
                        current = current with
                        {
                            End = Math.Max(current.End, rule.End),
                            Thickness = Math.Max(current.Thickness, rule.Thickness),
                            // The longer piece decides where the line is and how it looks.
                            Position = rule.Length > current.Length ? rule.Position : current.Position,
                            Color = rule.Length > current.Length ? rule.Color : current.Color,
                            Dashed = current.Dashed && rule.Dashed,
                        };
                    }
                    else
                    {
                        if (current is not null)
                            result.Add(current);
                        current = rule;
                    }
                }
                result.Add(current!);
                i = j;
            }
        }
        return result;
    }

    // ───────────────────────── Grids ─────────────────────────

    /// <summary>
    /// Ruled tables of a page; the words in them are taken out of <paramref name="words"/>. Grids are tried largest
    /// first, and a grid inside a table already found (a table in a cell) stays part of that cell.
    /// </summary>
    private static List<RuledTable> RuledTables(IEnumerable<PdfPath> paths, List<TextWord> words, List<Rule>? scanRules = null)
    {
        var (rules, shades) = PageRules(paths);
        // A scan's rules come from its pixels (ScanRules), joined like drawn ones: a scan breaks a printed line.
        if (scanRules is { Count: > 0 })
            rules = JoinRules([.. rules, .. scanRules]);
        var tables = new List<RuledTable>();
        foreach (var group in Grids(rules).OrderByDescending(g => Area(Extent(g))))
        {
            var extent = Extent(group);
            if (tables.Any(t => Overlaps(t.Bounds, extent)))
                continue;
            if (Table(group, words, shades, scan: scanRules is not null) is not { } table)
                continue;
            tables.Add(table);
            var taken = table.Cells.SelectMany(c => c.Words).ToHashSet();
            words.RemoveAll(taken.Contains);
            foreach (var cell in table.Cells)
                EvenSizes(cell.Words);
        }
        return tables;
    }

    /// <summary>
    /// Gives the recognized words of a cell one size, their median, where they are about that size. A line's size is
    /// measured from its words' widths, or is Tesseract's guess without the font; in a narrow column a line has two or three
    /// words, and a line read as 16 pt among 13 pt ones became a paragraph of its own.
    /// </summary>
    private static void EvenSizes(List<TextWord> words)
    {
        var sizes = words.Where(w => w.Recognized).Select(w => w.Size).ToList();
        if (sizes.Count == 0)
            return;
        var size = Median(sizes);
        for (var i = 0; i < words.Count; i++)
        {
            if (words[i].Recognized && Math.Abs(words[i].Size - size) <= 0.35 * size)
                words[i] = words[i] with { Size = size, Format = words[i].Format with { Size = (int)Math.Round(size * 100) } };
        }
    }

    /// <summary>Groups of rules that touch each other (a horizontal and a vertical rule crossing or meeting).</summary>
    private static IEnumerable<List<Rule>> Grids(List<Rule> rules)
    {
        var parent = Enumerable.Range(0, rules.Count).ToArray();
        int Find(int i) => parent[i] == i ? i : parent[i] = Find(parent[i]);
        for (var a = 0; a < rules.Count; a++)
        {
            if (!rules[a].Horizontal)
                continue;
            for (var b = 0; b < rules.Count; b++)
            {
                if (!rules[b].Horizontal && Touch(rules[a], rules[b]))
                    parent[Find(a)] = Find(b);
            }
        }
        return Enumerable.Range(0, rules.Count).GroupBy(Find).Select(g => g.Select(i => rules[i]).ToList())
            .Where(g => g.Any(r => r.Horizontal) && g.Any(r => !r.Horizontal) && g.Count >= 4);
    }

    private static bool Touch(Rule horizontal, Rule vertical)
    {
        var reach = RuleGap + Math.Max(horizontal.Thickness, vertical.Thickness) / 2;
        return vertical.Position >= horizontal.Start - reach && vertical.Position <= horizontal.End + reach
               && horizontal.Position >= vertical.Start - reach && horizontal.Position <= vertical.End + reach;
    }

    /// <summary>
    /// The box of a grid: its outer vertical and horizontal rules, or further out where most rules of the other
    /// direction reach (a table without side or bottom rules).
    /// </summary>
    private static PdfRectangle Extent(List<Rule> group)
    {
        var horizontal = group.Where(r => r.Horizontal).ToList();
        var vertical = group.Where(r => !r.Horizontal).ToList();
        var left = vertical.Min(r => r.Position);
        var right = vertical.Max(r => r.Position);
        var bottom = horizontal.Min(r => r.Position);
        var top = horizontal.Max(r => r.Position);
        left = Math.Min(left, Median(horizontal.Select(r => r.Start)));
        right = Math.Max(right, Median(horizontal.Select(r => r.End)));
        bottom = Math.Min(bottom, Median(vertical.Select(r => r.Start)));
        top = Math.Max(top, Median(vertical.Select(r => r.End)));
        return new PdfRectangle(left, bottom, right, top);
    }

    private static double Area(PdfRectangle box) => box.Width * box.Height;

    private static bool Overlaps(PdfRectangle a, PdfRectangle b) =>
        Math.Min(a.Right, b.Right) - Math.Max(a.Left, b.Left) > EdgeTolerance && Math.Min(a.Top, b.Top) - Math.Max(a.Bottom, b.Bottom) > EdgeTolerance;

    /// <summary>Positions closer than <see cref="EdgeTolerance"/> merged into one (their mean), sorted.</summary>
    private static List<double> Edges(IEnumerable<double> positions)
    {
        var result = new List<List<double>>();
        foreach (var position in positions.Order())
        {
            if (result.Count > 0 && position - result[^1][^1] <= EdgeTolerance)
                result[^1].Add(position);
            else
                result.Add([position]);
        }
        return result.Select(g => g.Average()).ToList();
    }

    /// <summary>
    /// The rule covering most of the segment from <paramref name="from"/> to <paramref name="to"/> on the line at
    /// <paramref name="position"/>, or null when rules cover less than half of it.
    /// </summary>
    private static Rule? Covering(List<Rule> rules, double position, double from, double to)
    {
        var length = to - from;
        if (length <= 0)
            return null;
        var covered = 0.0;
        Rule? best = null;
        var bestOverlap = 0.0;
        foreach (var rule in rules)
        {
            if (Math.Abs(rule.Position - position) > EdgeTolerance + rule.Thickness / 2)
                continue;
            var overlap = Math.Min(to, rule.End) - Math.Max(from, rule.Start);
            if (overlap <= 0)
                continue;
            covered += overlap;
            if (overlap > bestOverlap)
                (best, bestOverlap) = (rule, overlap);
        }
        return covered >= 0.5 * length ? best : null;
    }

    /// <summary>The cells a grid of rules draws: its column and row edges, and the cell (index) each unit belongs to.</summary>
    private sealed record CellGrid(List<double> Columns, List<double> Rows, int[,] Owner, List<RuledCell> Cells);

    /// <summary>The cells of a grid of rules, still without words; null when the rules draw no table.</summary>
    /// <param name="scan">The rules come from a scan's pixels: a boxed row of three or more columns is a table too (the
    /// rest of a table from the page before), as a scan has no drawing that would look like one.</param>
    private static CellGrid? CellsOf(List<Rule> group, bool scan)
    {
        var extent = Extent(group);
        if (GridCells(group, scan, extent) is { } grid)
            return grid;
        // Words in frames of their own inside the cells ("HỎA TỐC", "THƯỢNG KHẨN") cut L-shaped regions out of them.
        return scan && WithoutFrames(group, extent) is { } rest ? GridCells(rest, scan, extent) : null;
    }

    /// <summary>
    /// The rules of a grid without the frames drawn inside its cells, null when it has none. A frame has a side that ends
    /// at two rules which end there too, a U: no cell has such a side, as the rules around it go on or meet others. It goes
    /// with those two rules; the side across goes the same way, unless it lies on a rule of the table.
    /// </summary>
    private static List<Rule>? WithoutFrames(List<Rule> group, PdfRectangle extent)
    {
        static bool Near(double a, double b) => Math.Abs(a - b) <= EdgeTolerance;
        var frames = new HashSet<Rule>();
        foreach (var side in group.Where(r => r.Horizontal))
        {
            var ends = group.Where(r => !r.Horizontal && r.Position > extent.Left + EdgeTolerance && r.Position < extent.Right - EdgeTolerance
                                        && (Near(r.Start, side.Position) || Near(r.End, side.Position))).ToList();
            foreach (var left in ends.Where(r => Near(r.Position, side.Start)))
            {
                if (ends.FirstOrDefault(r => r != left && Near(r.Position, side.End) && Near(r.Start, left.Start) && Near(r.End, left.End)) is { } right)
                    frames.UnionWith([side, left, right]);
            }
        }
        return frames.Count == 0 ? null : group.Where(r => !frames.Contains(r)).ToList();
    }

    private static CellGrid? GridCells(List<Rule> group, bool scan, PdfRectangle extent)
    {
        var horizontal = group.Where(r => r.Horizontal).ToList();
        var vertical = group.Where(r => !r.Horizontal).ToList();
        var xs = Edges(vertical.Select(r => r.Position).Where(x => x > extent.Left && x < extent.Right).Append(extent.Left).Append(extent.Right));
        var ys = Edges(horizontal.Select(r => r.Position).Where(y => y > extent.Bottom && y < extent.Top).Append(extent.Bottom).Append(extent.Top));
        ys.Reverse(); // top to bottom

        // Grid lines that separate no two units anywhere (a rule too short to bound a cell) are dropped.
        bool VerticalEdge(int c, int r) => Covering(vertical, xs[c], ys[r + 1], ys[r]) is not null;
        bool HorizontalEdge(int r, int c) => Covering(horizontal, ys[r], xs[c], xs[c + 1]) is not null;
        bool Boxed() => Enumerable.Range(0, xs.Count).All(c => Enumerable.Range(0, ys.Count - 1).All(r => VerticalEdge(c, r)))
                        && Enumerable.Range(0, ys.Count).All(r => Enumerable.Range(0, xs.Count - 1).All(c => HorizontalEdge(r, c)));
        while (true)
        {
            var column = Enumerable.Range(1, Math.Max(0, xs.Count - 2)).FirstOrDefault(c => !Enumerable.Range(0, ys.Count - 1).Any(r => VerticalEdge(c, r)));
            if (column > 0)
            {
                xs.RemoveAt(column);
                continue;
            }
            var row = Enumerable.Range(1, Math.Max(0, ys.Count - 2)).FirstOrDefault(r => !Enumerable.Range(0, xs.Count - 1).Any(c => HorizontalEdge(r, c)));
            if (row == 0)
                break;
            ys.RemoveAt(row);
        }
        var (rows, columns) = (ys.Count - 1, xs.Count - 1);
        if (rows < (scan && columns >= 3 && Boxed() ? 1 : 2) || columns < 2 || rows * columns > 2500)
            return null;

        // Units of the grid joined where no rule separates them; each group must be a rectangle (a cell).
        var owner = new int[rows, columns];
        var parent = Enumerable.Range(0, rows * columns).ToArray();
        int Find(int i) => parent[i] == i ? i : parent[i] = Find(parent[i]);
        for (var r = 0; r < rows; r++)
        {
            for (var c = 0; c < columns; c++)
            {
                if (c + 1 < columns && !VerticalEdge(c + 1, r))
                    parent[Find(r * columns + c)] = Find(r * columns + c + 1);
                if (r + 1 < rows && !HorizontalEdge(r + 1, c))
                    parent[Find(r * columns + c)] = Find((r + 1) * columns + c);
            }
        }
        var cells = new List<RuledCell>();
        foreach (var unit in Enumerable.Range(0, rows * columns).GroupBy(Find))
        {
            var (top, bottom) = (unit.Min(u => u / columns), unit.Max(u => u / columns));
            var (left, right) = (unit.Min(u => u % columns), unit.Max(u => u % columns));
            if ((bottom - top + 1) * (right - left + 1) != unit.Count())
                return null; // an L-shaped region: not a table cell
            var cell = new RuledCell(top, left, bottom - top + 1, right - left + 1, new PdfRectangle(xs[left], ys[bottom + 1], xs[right + 1], ys[top]));
            foreach (var u in unit)
                owner[u / columns, u % columns] = cells.Count;
            cells.Add(cell);
        }
        if (cells.Count < 4 && (cells.Select(c => c.Row).Distinct().Count() < 2 || cells.Select(c => c.Column).Distinct().Count() < 2))
            return null;
        return new CellGrid(xs, ys, owner, cells);
    }

    /// <summary>The table a grid of rules draws, with the words in its cells; null when it does not look like one.</summary>
    /// <param name="scan">The rules come from a scan's pixels (<see cref="CellsOf"/>).</param>
    private static RuledTable? Table(List<Rule> group, List<TextWord> words, List<(PdfRectangle Bounds, string Color)> shades, bool scan = false)
    {
        if (CellsOf(group, scan) is not { } grid)
            return null;
        var (xs, ys, owner, cells) = grid;
        var (rows, columns) = (ys.Count - 1, xs.Count - 1);
        var horizontal = group.Where(r => r.Horizontal).ToList();
        var vertical = group.Where(r => !r.Horizontal).ToList();

        // Words by their centre; a rule through the middle of a word means this is no table around text. Except a word
        // that runs on past its cell's right rule: a spreadsheet cuts long text off at the cell (the PDF only clips the
        // rest) or lets it run into the empty cell next to it. A few of those stay in the cell they start in.
        var bounds = new PdfRectangle(xs[0], ys[^1], xs[^1], ys[0]);
        bool Inside(double x, double y) => x > bounds.Left && x < bounds.Right && y > bounds.Bottom && y < bounds.Top;
        var overflows = Math.Max(1, words.Count(w => Inside((w.Left + w.Right) / 2, (w.Top + w.Bottom) / 2)) / 20);
        foreach (var word in words)
        {
            var (x, y) = ((word.Left + word.Right) / 2, (word.Top + word.Bottom) / 2);
            if (!Inside(x, y))
                continue;
            // A recognized word's box is only roughly where the scan shows it: Tesseract sets every word of what it takes
            // for a line on that line's baseline, and its lines run across a table's columns. Such a word goes by its
            // centre and the part before a rule; it can't tell that the grid is no table.
            var band = (word.Top - word.Bottom) * 0.3;
            if (!word.Recognized && horizontal.Any(h => h.Position > word.Bottom + band && h.Position < word.Top - band && h.Start < word.Right - 1 && h.End > word.Left + 1))
                return null;
            var through = vertical.Where(v => v.Position > word.Left + 1 && v.Position < word.Right - 1 && v.Start < y && v.End > y).ToList();
            if (through.Count > 0)
            {
                if (!word.Recognized && --overflows < 0)
                    return null;
                x = (word.Left + through.Min(v => v.Position)) / 2;
            }
            var column = Math.Clamp(xs.FindLastIndex(e => e <= x), 0, columns - 1);
            var row = Math.Clamp(ys.FindLastIndex(e => e >= y), 0, rows - 1);
            cells[owner[row, column]].Words.Add(word);
        }
        if (cells.Count(c => c.Words.Count > 0) < 2)
            return null;

        foreach (var cell in cells)
        {
            var box = cell.Bounds;
            cell.Borders = new HBorders(
                Border(Covering(vertical, box.Left, box.Bottom, box.Top)),
                Border(Covering(vertical, box.Right, box.Bottom, box.Top)),
                Border(Covering(horizontal, box.Top, box.Left, box.Right)),
                Border(Covering(horizontal, box.Bottom, box.Left, box.Right)));
            // Shading: a filled rectangle inside the table that covers most of the cell.
            cell.Fill = shades.LastOrDefault(s => s.Bounds.Left >= bounds.Left - EdgeTolerance && s.Bounds.Right <= bounds.Right + EdgeTolerance
                                                  && s.Bounds.Bottom >= bounds.Bottom - EdgeTolerance && s.Bounds.Top <= bounds.Top + EdgeTolerance
                                                  && Intersection(s.Bounds, box) >= 0.8 * Area(box)).Color;
        }

        var table = new RuledTable(bounds, [.. xs], [.. ys], cells);
        var paddings = cells.Where(c => c.Words.Count > 0).Select(c => c.Words.Min(w => w.Left) - c.Bounds.Left).ToList();
        table.Padding = Math.Clamp(paddings.Min(), 1, 8);
        return table;
    }

    /// <summary>
    /// Moves each picture that lies in a cell of <paramref name="tables"/> into that cell (#1082): its centre is in the
    /// cell and at least half of it is. Returns the pictures left for the page; a picture behind or across the whole
    /// table stays there.
    /// </summary>
    private static List<Item> PlacePictures(List<RuledTable> tables, IEnumerable<Item> pictures)
    {
        var rest = new List<Item>();
        foreach (var picture in pictures)
        {
            var box = picture.PictureBounds!.Value;
            var center = new PdfPoint((box.Left + box.Right) / 2, (box.Bottom + box.Top) / 2);
            var cell = tables.SelectMany(t => t.Cells)
                .FirstOrDefault(c => Inside(c.Bounds, center) && Intersection(c.Bounds, box) >= 0.5 * Area(box));
            if (cell is null)
                rest.Add(picture);
            else
                cell.Pictures.Add(picture);
        }
        return rest;
    }

    private static HBorder Border(Rule? rule) => rule is null
        ? HBorder.None
        : new HBorder(rule.Dashed ? HBorderStyle.Dash : HBorderStyle.Solid, Math.Max(0.1, rule.Thickness * 25.4 / 72), rule.Color);

    private static double Intersection(PdfRectangle a, PdfRectangle b) =>
        Math.Max(0, Math.Min(a.Right, b.Right) - Math.Max(a.Left, b.Left)) * Math.Max(0, Math.Min(a.Top, b.Top) - Math.Max(a.Bottom, b.Bottom));

    // ───────────────────────── Building ─────────────────────────

    /// <summary>
    /// The table of a ruled table item: column widths and row heights from the PDF, each cell's text read like a page
    /// (paragraphs, alignment within the cell, fonts), borders and shading per cell.
    /// </summary>
    private static HTable TableBlock(Item item, double lineRatio, ExactFonts? fonts)
    {
        var grid = item.Table!;
        var padding = grid.Padding;
        var rules = Enumerable.Range(0, grid.Rows.Length - 1).Select(r => RowRule(grid, r)).ToArray();
        var marginY = CellMarginsY(grid, rules);
        var table = new HTable
        {
            ColumnCount = grid.Columns.Length - 1,
            ColumnWidths = [.. grid.Columns.Zip(grid.Columns.Skip(1), (a, b) => Hwp(b - a))],
            Borders = HBorders.Empty,
            CellMargin = new HInsets(Hwp(padding), Hwp(padding), Hwp(marginY), Hwp(marginY)),
        };
        var containerWidth = item.ContainerRight - item.ContainerLeft;
        var center = (grid.Bounds.Left + grid.Bounds.Right) / 2;
        if (Math.Abs(center - (item.ContainerLeft + item.ContainerRight) / 2) < Math.Max(6, containerWidth * 0.05) && grid.Bounds.Width < containerWidth * 0.9)
            table.Align = HAlign.Center;
        else if (grid.Bounds.Left - item.ContainerLeft > 2 || item.HangsOut)
            table.Indent = Hwp(grid.Bounds.Left - item.ContainerLeft);

        for (var r = 0; r < grid.Rows.Length - 1; r++)
        {
            // Word sets a row at least this high plus the cells' top and bottom margins and the rule above it (measured
            // with Word 16: a 13.3 pt row of the PDF came out 16.1 pt, and a table of 23 rows ran onto a second page).
            var height = grid.Rows[r] - grid.Rows[r + 1] - 2 * marginY - rules[r];
            table.Rows.Add(new HRow { Height = Hwp(Math.Max(1, height)) });
        }
        var noHeadings = new Dictionary<double, int>();
        // An empty cell still holds a paragraph: at the document's default size (10 pt, Word's single spacing) it made
        // every row of a table of 7 pt figures taller than the PDF's, and the table ran over more pages (TG6).
        var sizes = grid.Cells.SelectMany(c => c.Words).Select(w => w.Size).ToList();
        var emptySize = sizes.Count > 0 ? sizes.Min() : 10;
        foreach (var cell in grid.Cells.OrderBy(c => c.Row).ThenBy(c => c.Column))
        {
            var hcell = new HCell
            {
                Column = cell.Column,
                RowSpan = cell.RowSpan,
                ColSpan = cell.ColumnSpan,
                Borders = cell.Borders,
                Fill = cell.Fill,
            };
            // Text and pictures from top to bottom as in the PDF; pictures side by side share a paragraph.
            var texts = cell.Words.Count > 0 ? TextItems(cell.Words, grid.Layout) : [];
            if (grid.Separators.Count > 0)
                AttachRules(texts, grid.Separators);
            if (grid.Layout)
                MarkCentredStacks(texts);
            var items = texts.Concat(cell.Pictures).OrderByDescending(i => i.Top).ThenBy(i => i.Left).ToList();
            var (innerLeft, innerRight) = (cell.Bounds.Left + padding, cell.Bounds.Right - padding);
            Item? previous = null;
            for (var i = 0; i < items.Count; i++)
            {
                var part = items[i];
                (part.ContainerLeft, part.ContainerRight) = (innerLeft, innerRight);
                if (!part.IsPicture)
                {
                    AddAfterRule(hcell.Blocks, TextParagraph(part, previous, noHeadings, lineRatio, fonts, grid.Layout), previous);
                    if (part.RuleBelow is { } rule)
                        hcell.Blocks.Add(RuleParagraph(part, rule));
                    previous = part;
                    continue;
                }
                var row = new List<Item> { part };
                while (i + 1 < items.Count && items[i + 1].IsPicture && SideBySide(part, items[i + 1]))
                {
                    var next = items[++i];
                    (next.ContainerLeft, next.ContainerRight) = (innerLeft, innerRight);
                    row.Add(next);
                }
                AddAfterRule(hcell.Blocks, PictureParagraph(row, previous, innerRight - innerLeft), previous);
                previous = row.MinBy(p => p.Bottom);
            }
            if (items.Count > 0)
                hcell.VerticalAlign = VerticalAlign(cell, items);
            else
                hcell.Blocks.Add(EmptyCellParagraph(emptySize));
            table.Rows[cell.Row].Cells.Add(hcell);
        }
        return table;
    }

    /// <summary>The thickest rule (points) over row <paramref name="row"/> of <paramref name="grid"/>.</summary>
    private static double RowRule(RuledTable grid, int row) =>
        grid.Cells.Where(c => c.Row == row).Select(c => c.Borders.Top.Style == HBorderStyle.None ? 0 : c.Borders.Top.WidthMm * 72 / 25.4)
            .DefaultIfEmpty(0).Max();

    /// <summary>
    /// Space (points) above and below the text in the cells: <see cref="CellMarginY"/>, or less when a row of one line of
    /// text leaves less room in the PDF. Word sets a line of 13 pt Times 15 pt high: with a point of margin above and below,
    /// the 15.4 pt rows of a schedule came out 17.5 pt, and a page of 26 rows pushed its last row onto a page of its own.
    /// </summary>
    private static double CellMarginsY(RuledTable grid, double[] rules)
    {
        var margin = CellMarginY;
        foreach (var cell in grid.Cells.Where(c => c.RowSpan == 1 && c.Words.Count > 0))
        {
            var size = cell.Words.Max(w => w.Size);
            var first = cell.Words[0].Baseline;
            if (cell.Words.Any(w => Math.Abs(w.Baseline - first) > 0.3 * size))
                continue; // more than one line
            var room = grid.Rows[cell.Row] - grid.Rows[cell.Row + 1] - rules[cell.Row] - LineHeight * size;
            margin = Math.Min(margin, Math.Max(0, room / 2));
        }
        return margin;
    }

    /// <summary>The height of a single-spaced line in Word, relative to its size (Times New Roman, Arial: about 1.15).</summary>
    private const double LineHeight = 1.15;

    /// <summary>The paragraph of an empty cell: as small as the table's smallest text, so the row keeps the PDF's height.</summary>
    private static HParagraph EmptyCellParagraph(double size) => new()
    {
        Format = new HParaFormat(Before: 0, After: 0, LineSpacing: new HLineSpacing(HLineSpacingKind.AtLeast, Hwp(size))),
        MarkFormat = new HCharFormat(Size: (int)(Math.Round(size * 2) * 50)),
    };

    /// <summary>Two pictures next to each other: they overlap over at least half the height of the smaller one.</summary>
    private static bool SideBySide(Item a, Item b) =>
        Math.Min(a.Top, b.Top) - Math.Max(a.Bottom, b.Bottom) >= 0.5 * Math.Min(a.Top - a.Bottom, b.Top - b.Bottom);

    /// <summary>Text about as far from the top as from the bottom of a taller cell is centred; text at the bottom stays there.</summary>
    private static HVerticalAlign VerticalAlign(RuledCell cell, List<Item> items)
    {
        var above = cell.Bounds.Top - items.Max(i => i.Top);
        var below = items.Min(i => i.Bottom) - cell.Bounds.Bottom;
        if (above < 0 || below < 0)
            return HVerticalAlign.Top;
        if (Math.Abs(above - below) <= Math.Max(2, 0.25 * (above + below)) && above + below > 4)
            return HVerticalAlign.Center;
        return below < 0.4 * above && above > items[0].Size * 1.5 ? HVerticalAlign.Bottom : HVerticalAlign.Top;
    }
}
