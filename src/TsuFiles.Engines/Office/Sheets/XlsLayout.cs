// Column widths and row heights of an XLS file, read from the BIFF records themselves. ExcelDataReader only reports
// widths whose "set by the user" flag is on (LibreOffice never sets it) and every row's height without telling
// custom from automatic ones; Excel uses the COLINFO width and the ROW "unsynced" flag, so this reads those. It also
// reads the FONT records and the colour PALETTE, which ExcelDataReader leaves out (it only gives a cell's font index),
// and the print settings (gridlines, margins, orientation, scale), which it does not read at all.
// Encrypted workbooks and pre-Excel 5 files return null: the reader then falls back to ExcelDataReader's values.

using System.Buffers.Binary;
using System.Text;
using TsuFiles.Engines.Office.Ooxml;

namespace TsuFiles.Engines.Office.Sheets;

internal static class XlsLayout
{
    /// <summary>Columns and rows of one worksheet that differ from the defaults.</summary>
    /// <param name="Columns">Width in characters (as XLSX stores it) and hidden flag, by 0-based column.</param>
    /// <param name="Rows">Height in points, whether it is a custom height, and hidden flag, by 0-based row.</param>
    public sealed record Sheet(Dictionary<int, (double Width, bool Hidden)> Columns, Dictionary<int, (double Points, bool Custom, bool Hidden)> Rows)
    {
        /// <summary>PRINTGRIDLINES: the grid prints.</summary>
        public bool PrintGridLines { get; set; }

        /// <summary>LEFTMARGIN, RIGHTMARGIN, TOPMARGIN, BOTTOMMARGIN and SETUP's header / footer margins, in inches.</summary>
        public PageMargins Margins { get; set; } = PageMargins.Normal;

        /// <summary>SETUP: landscape, the "Adjust to" percentage (null at 100 % or when fitted to pages) and the first page number.</summary>
        public bool Landscape { get; set; }
        public int? Scale { get; set; }
        public int? FirstPageNumber { get; set; }
    }

    /// <summary>A FONT record: size in points, weight, italic, underline, strike-out, face name and colour index.</summary>
    public sealed record Font(double Points, bool Bold, bool Italic, bool Underline, bool Strike, string? Name, int ColorIndex = AutomaticColor);

    /// <summary>The colour index of "automatic" (window text) in a FONT record.</summary>
    public const int AutomaticColor = 0x7FFF;

    /// <summary>
    /// Worksheets in workbook order (chart sheets left out, like ExcelDataReader), the FONT records and the PALETTE
    /// record's colours ("#RRGGBB" for indexes 8, 9, ...; empty = Excel's default palette).
    /// </summary>
    public sealed record Book(List<Sheet> Sheets, List<Font> Fonts, List<string>? Palette = null)
    {
        /// <summary>
        /// A colour index as "#RRGGBB": 0-7 are fixed, 8-63 come from the PALETTE record when there is one, else
        /// Excel's default palette; null for automatic (0x7FFF, 0x40 window text, 0x41 window background) and the rest.
        /// </summary>
        public string? ColorAt(int index) =>
            index is >= 8 and < 64 && Palette is { } palette && index - 8 < palette.Count
                ? palette[index - 8]
                : OoxmlColors.IndexedColor(index);

        /// <summary>
        /// The font of <see cref="ExcelDataReader.CellStyle.FontIndex"/>: the FONT record at that position.
        /// BIFF has no font 4 (an XF's font 5 is the 5th record); ExcelDataReader has already taken that off.
        /// </summary>
        public Font? FontAt(int index) => index >= 0 ? Fonts.ElementAtOrDefault(index) : null;
    }

    private const int MaxColumn = 16_383;

    /// <summary>The layout of every worksheet and the workbook's fonts.</summary>
    public static Book? Read(string path)
    {
        try
        {
            return WorkbookStream(File.ReadAllBytes(path)) is { } workbook ? Parse(workbook) : null;
        }
        catch (Exception ex) when (ex is ArgumentException or IndexOutOfRangeException or InvalidDataException or IOException or OverflowException)
        {
            return null;
        }
    }

    // ───────────────────────── BIFF records ─────────────────────────

    // internal (cùng WorkbookStream): ForkFuzzTests gọi thẳng, vì Read nuốt cả lỗi lập trình (IndexOutOfRange).
    internal static Book? Parse(byte[] stream)
    {
        var offsets = new List<int>();
        var fonts = new List<Font>();
        List<string>? palette = null;
        var biff8 = true;
        foreach (var (id, data) in Records(stream, 0))
        {
            switch (id)
            {
                case 0x0809 when data.Length >= 2: // BOF: 0x0600 = BIFF8, 0x0500 = BIFF5/7
                    biff8 = BinaryPrimitives.ReadUInt16LittleEndian(data) >= 0x0600;
                    break;
                case 0x0031 when data.Length >= 15: // FONT
                    fonts.Add(ReadFont(data, biff8));
                    break;
                case 0x0092 when data.Length >= 2: // PALETTE: count, then R, G, B, reserved per colour from index 8
                    palette = [];
                    var count = Math.Min((int)BinaryPrimitives.ReadUInt16LittleEndian(data), 56);
                    for (var i = 0; i < count && 2 + i * 4 + 3 <= data.Length; i++)
                        palette.Add($"#{data[2 + i * 4]:X2}{data[3 + i * 4]:X2}{data[4 + i * 4]:X2}");
                    break;
                case 0x002F: // FILEPASS: everything after it is encrypted
                    return null;
                case 0x0085 when data.Length >= 6 && data[5] == 0: // BOUNDSHEET of a worksheet
                    offsets.Add(BinaryPrimitives.ReadInt32LittleEndian(data));
                    break;
            }
        }

        var sheets = new List<Sheet>();
        foreach (var offset in offsets)
        {
            var sheet = new Sheet([], []);
            var fitted = false;
            int? scale = null;
            foreach (var (id, data) in Records(stream, offset))
            {
                switch (id)
                {
                    case 0x002B when data.Length >= 2: // PRINTGRIDLINES
                        sheet.PrintGridLines = BinaryPrimitives.ReadUInt16LittleEndian(data) == 1;
                        continue;
                    case 0x0026 or 0x0027 or 0x0028 or 0x0029 when data.Length >= 8: // LEFT / RIGHT / TOP / BOTTOMMARGIN
                        var inches = BinaryPrimitives.ReadDoubleLittleEndian(data);
                        sheet.Margins = id switch
                        {
                            0x0026 => sheet.Margins with { Left = inches },
                            0x0027 => sheet.Margins with { Right = inches },
                            0x0028 => sheet.Margins with { Top = inches },
                            _ => sheet.Margins with { Bottom = inches },
                        };
                        continue;
                    case 0x0081 when data.Length >= 2: // WSBOOL: bit 8 fFitToPage
                        fitted = (BinaryPrimitives.ReadUInt16LittleEndian(data) & 0x0100) != 0;
                        continue;
                    case 0x00A1 when data.Length >= 34: // SETUP
                        // grbit: bit 1 portrait, bit 2 printer data not valid (no orientation or scale), bit 6 no orientation,
                        // bit 7 use the start page; then the header and footer margins as doubles at 16 and 24.
                        var flags = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(10));
                        var valid = (flags & 0x04) == 0;
                        sheet.Landscape = valid && (flags & 0x40) == 0 && (flags & 0x02) == 0;
                        var percent = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(2));
                        scale = valid && percent is >= 10 and <= 400 and not 100 ? percent : null;
                        var start = BinaryPrimitives.ReadInt16LittleEndian(data.AsSpan(4));
                        sheet.FirstPageNumber = (flags & 0x80) != 0 && start > 0 ? start : null;
                        sheet.Margins = sheet.Margins with
                        {
                            Header = BinaryPrimitives.ReadDoubleLittleEndian(data.AsSpan(16)),
                            Footer = BinaryPrimitives.ReadDoubleLittleEndian(data.AsSpan(24)),
                        };
                        continue;
                }
                if (id == 0x007D && data.Length >= 10) // COLINFO
                {
                    var first = BinaryPrimitives.ReadUInt16LittleEndian(data);
                    var last = Math.Min((int)BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(2)), MaxColumn);
                    var width = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(4)) / 256.0;
                    var hidden = (data[8] & 0x01) != 0 || width == 0;
                    for (var c = first; c <= last; c++)
                        sheet.Columns[c] = (width, hidden);
                }
                else if (id == 0x0208 && data.Length >= 14) // ROW
                {
                    var height = (BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(6)) & 0x7FFF) / 20.0;
                    var flags = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(12));
                    sheet.Rows[BinaryPrimitives.ReadUInt16LittleEndian(data)] = (height, (flags & 0x40) != 0, (flags & 0x20) != 0);
                }
            }
            sheet.Scale = fitted ? null : scale;
            sheet.Margins = sheet.Margins.Sane();
            sheets.Add(sheet);
        }
        return new Book(sheets, fonts, palette);
    }

    /// <summary>
    /// FONT: height in twips, flags (bit 1 italic, bit 3 strike-out), colour index, weight (700 = bold),
    /// super/subscript, underline, family, charset, reserved, then the name: a 1-byte length and, in BIFF8, a
    /// flags byte (bit 0: UTF-16) before the characters; BIFF5 names are 8-bit (cp1252 covers the font names
    /// that matter: Times New Roman, Arial, VNI-Times...).
    /// </summary>
    private static Font ReadFont(byte[] data, bool biff8)
    {
        var points = BinaryPrimitives.ReadUInt16LittleEndian(data) / 20.0;
        var flags = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(2));
        var weight = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(6));
        var length = data[14];
        string? name = null;
        if (biff8 && data.Length >= 16)
        {
            var wide = (data[15] & 0x01) != 0;
            var bytes = Math.Min(length * (wide ? 2 : 1), data.Length - 16);
            name = wide ? Encoding.Unicode.GetString(data, 16, bytes & ~1) : Encoding.Latin1.GetString(data, 16, bytes);
        }
        else if (!biff8)
        {
            name = Encoding.Latin1.GetString(data, 15, Math.Min(length, data.Length - 15));
        }
        name = name?.TrimEnd('\0').Trim();
        return new Font(points, weight >= 700, (flags & 0x02) != 0, data[10] != 0, (flags & 0x08) != 0, string.IsNullOrEmpty(name) ? null : name,
            BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(4)));
    }

    /// <summary>The records of one substream: from its BOF up to its EOF (or the next BOF).</summary>
    private static IEnumerable<(int Id, byte[] Data)> Records(byte[] stream, int offset)
    {
        if (offset < 0 || offset + 4 > stream.Length || BinaryPrimitives.ReadUInt16LittleEndian(stream.AsSpan(offset)) != 0x0809)
            yield break;
        var position = offset;
        var first = true;
        while (position + 4 <= stream.Length)
        {
            var id = BinaryPrimitives.ReadUInt16LittleEndian(stream.AsSpan(position));
            var length = BinaryPrimitives.ReadUInt16LittleEndian(stream.AsSpan(position + 2));
            if (id == 0x000A || id == 0x0809 && !first || position + 4 + length > stream.Length)
                yield break;
            yield return (id, stream.AsSpan(position + 4, length).ToArray());
            position += 4 + length;
            first = false;
        }
    }

    // ───────────────────────── Compound file ─────────────────────────

    private const uint LastSector = 0xFFFFFFFA; // sector numbers at and above are markers (end of chain, free, ...)

    /// <summary>The "Workbook" (Excel 97+) or "Book" (Excel 5/95) stream of a compound file; null if there is none.</summary>
    internal static byte[]? WorkbookStream(byte[] file)
    {
        if (file.Length < 512 || BinaryPrimitives.ReadUInt64LittleEndian(file) != 0xE11AB1A1E011CFD0)
            return null;
        var sectorSize = 1 << BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(30));
        var miniSectorSize = 1 << BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(32));
        if (sectorSize is not (512 or 4096) || miniSectorSize > sectorSize)
            return null;
        var sectorCount = (file.Length + sectorSize - 1) / sectorSize;
        ArraySegment<byte> Sector(uint index)
        {
            var start = (int)Math.Min((long)(index + 1) * sectorSize, file.Length);
            return new ArraySegment<byte>(file, start, Math.Min(sectorSize, file.Length - start));
        }

        // The FAT is listed by the header (109 sectors) and, in big files, a chain of DIFAT sectors.
        var fatSectors = new List<uint>();
        for (var i = 0; i < 109; i++)
            fatSectors.Add(BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(76 + i * 4)));
        for (var difat = BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(68)); difat < LastSector && fatSectors.Count < sectorCount * 2;)
        {
            var sector = Sector(difat);
            if (sector.Count < sectorSize)
                break;
            for (var i = 0; i + 4 < sector.Count; i += 4)
                fatSectors.Add(BinaryPrimitives.ReadUInt32LittleEndian(sector.AsSpan(i)));
            difat = BinaryPrimitives.ReadUInt32LittleEndian(sector.AsSpan(sector.Count - 4));
        }
        var fat = new List<uint>();
        foreach (var sector in fatSectors.Where(s => s < LastSector))
        {
            var data = Sector(sector);
            for (var i = 0; i + 4 <= data.Count; i += 4)
                fat.Add(BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(i)));
        }

        // A stream's sectors, each pointing to the next one in the table; the step count stops broken, circular chains.
        byte[] Chain(uint start, List<uint> table, Func<uint, ArraySegment<byte>> read)
        {
            var bytes = new List<byte>();
            for (uint s = start, steps = 0; s < LastSector && s < table.Count && steps <= table.Count; s = table[(int)s], steps++)
                bytes.AddRange(read(s));
            return [.. bytes];
        }

        var directory = Chain(BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(48)), fat, Sector);
        (uint Start, long Size)? workbook = null;
        for (var i = 0; i + 128 <= directory.Length && workbook is null; i += 128)
        {
            var entry = directory.AsSpan(i, 128);
            var nameLength = Math.Clamp((int)BinaryPrimitives.ReadUInt16LittleEndian(entry[64..]) - 2, 0, 62);
            var name = Encoding.Unicode.GetString(entry[..nameLength]);
            if (entry[66] == 2 && (name.Equals("Workbook", StringComparison.OrdinalIgnoreCase) || name.Equals("Book", StringComparison.OrdinalIgnoreCase)))
                workbook = (BinaryPrimitives.ReadUInt32LittleEndian(entry[116..]), BinaryPrimitives.ReadUInt32LittleEndian(entry[120..]));
        }
        if (workbook is not { } stream || directory.Length < 128)
            return null;

        byte[] bytes;
        if (stream.Size < BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(56)))
        {
            // Small streams live in the mini stream (held by the root entry), addressed through the mini FAT.
            var miniStream = Chain(BinaryPrimitives.ReadUInt32LittleEndian(directory.AsSpan(116)), fat, Sector);
            var miniFatBytes = Chain(BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(60)), fat, Sector);
            var miniFat = new List<uint>();
            for (var i = 0; i + 4 <= miniFatBytes.Length; i += 4)
                miniFat.Add(BinaryPrimitives.ReadUInt32LittleEndian(miniFatBytes.AsSpan(i)));
            bytes = Chain(stream.Start, miniFat, s =>
                (long)(s + 1) * miniSectorSize <= miniStream.Length ? new ArraySegment<byte>(miniStream, (int)s * miniSectorSize, miniSectorSize) : []);
        }
        else
        {
            bytes = Chain(stream.Start, fat, Sector);
        }
        return bytes.Length >= stream.Size ? bytes[..(int)stream.Size] : null;
    }
}
