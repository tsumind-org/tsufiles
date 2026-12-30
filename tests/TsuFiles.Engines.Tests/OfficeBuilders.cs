// Builds small .xlsx files for tests, so the built-in spreadsheet reader can be tested without sample documents (see
// DocxBuilder for .docx).

using System.Globalization;
using System.IO.Compression;
using System.Security;
using System.Text;

namespace TsuFiles.Engines.Tests;

/// <summary>Writes the parts of an OPC package (the zip format of DOCX and XLSX).</summary>
internal static class OpcWriter
{
    public const string Declaration = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>";

    public static void Save(string path, IReadOnlyDictionary<string, string> parts, IReadOnlyDictionary<string, byte[]> media)
    {
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var (name, xml) in parts)
        {
            using var writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false));
            writer.Write(Declaration + xml);
        }
        foreach (var (name, bytes) in media)
        {
            using var stream = zip.CreateEntry(name).Open();
            stream.Write(bytes);
        }
    }

    public static string Relationships(IEnumerable<(string Id, string Type, string Target)> relationships) =>
        "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
        string.Concat(relationships.Select(r => $"<Relationship Id=\"{r.Id}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/{r.Type}\" Target=\"{r.Target}\"/>")) +
        "</Relationships>";

    public static string ContentTypes(IEnumerable<(string Part, string Type)> overrides) =>
        "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
        "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
        "<Default Extension=\"png\" ContentType=\"image/png\"/>" +
        string.Concat(overrides.Select(o => $"<Override PartName=\"/{o.Part}\" ContentType=\"application/vnd.openxmlformats-officedocument.{o.Type}+xml\"/>")) +
        "</Types>";

    public static string Escape(string text) => SecurityElement.Escape(text);
}

/// <summary>A workbook with shared strings, a fixed style sheet and any number of sheets.</summary>
internal sealed class XlsxBuilder
{
    private const string Namespaces = "xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"";

    // Styles (cellXfs index):
    public const int Plain = 0;
    public const int Header = 1;   // bold white text on #1F4E79, thin borders, centered
    public const int Won = 2;      // #,##0"원"
    public const int Date = 3;     // built-in 14
    public const int Percent = 4;  // 0.0%
    public const int Total = 5;    // bold red, thin top border, #,##0"원"

    private const string StyleSheet =
        "<numFmts count=\"2\"><numFmt numFmtId=\"164\" formatCode=\"#,##0&quot;원&quot;\"/><numFmt numFmtId=\"165\" formatCode=\"0.0%\"/></numFmts>" +
        "<fonts count=\"3\"><font><sz val=\"11\"/><name val=\"맑은 고딕\"/></font><font><b/><sz val=\"11\"/><color rgb=\"FFFFFFFF\"/><name val=\"맑은 고딕\"/></font>" +
        "<font><b/><sz val=\"11\"/><color rgb=\"FFC00000\"/><name val=\"맑은 고딕\"/></font></fonts>" +
        "<fills count=\"3\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill>" +
        "<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FF1F4E79\"/><bgColor indexed=\"64\"/></patternFill></fill></fills>" +
        "<borders count=\"3\"><border><left/><right/><top/><bottom/><diagonal/></border>" +
        "<border><left style=\"thin\"><color indexed=\"64\"/></left><right style=\"thin\"><color indexed=\"64\"/></right><top style=\"thin\"><color indexed=\"64\"/></top><bottom style=\"thin\"><color indexed=\"64\"/></bottom><diagonal/></border>" +
        "<border><left/><right/><top style=\"thin\"><color auto=\"1\"/></top><bottom/><diagonal/></border></borders>" +
        "<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>" +
        "<cellXfs count=\"6\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/>" +
        "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"2\" borderId=\"1\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\" applyAlignment=\"1\"><alignment horizontal=\"center\" vertical=\"center\"/></xf>" +
        "<xf numFmtId=\"164\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/>" +
        "<xf numFmtId=\"14\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/>" +
        "<xf numFmtId=\"165\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/>" +
        "<xf numFmtId=\"164\" fontId=\"2\" fillId=\"0\" borderId=\"2\" xfId=\"0\" applyNumberFormat=\"1\" applyFont=\"1\" applyBorder=\"1\"/></cellXfs>";

    private readonly List<(string Name, string Xml, bool Hidden)> _sheets = [];
    private readonly List<string> _strings = [];

    /// <summary>A shared-string cell.</summary>
    public string Text(string reference, string text, int style = Plain)
    {
        var index = _strings.IndexOf(text);
        if (index < 0)
        {
            index = _strings.Count;
            _strings.Add(text);
        }
        return $"<c r=\"{reference}\" s=\"{style}\" t=\"s\"><v>{index}</v></c>";
    }

    public static string Number(string reference, double value, int style = Plain) =>
        $"<c r=\"{reference}\" s=\"{style}\"><v>{value.ToString(CultureInfo.InvariantCulture)}</v></c>";

    /// <summary>A row element; <paramref name="cells"/> from <see cref="Text"/> and <see cref="Number"/>.</summary>
    public static string Row(int number, params string[] cells) => $"<row r=\"{number}\">{string.Concat(cells)}</row>";

    /// <param name="rows">Rows of sheetData.</param>
    /// <param name="before">Elements before sheetData (sheetViews, cols).</param>
    /// <param name="after">Elements after sheetData (mergeCells).</param>
    public XlsxBuilder Sheet(string name, string rows, string before = "", string after = "", bool hidden = false)
    {
        _sheets.Add((name, $"<worksheet {Namespaces}>{before}<sheetData>{rows}</sheetData>{after}</worksheet>", hidden));
        return this;
    }

    /// <summary>A <c>definedNames</c> element for the workbook (print titles, print areas), or empty.</summary>
    public string DefinedNames { get; set; } = "";

    public string Save(string path)
    {
        var parts = new Dictionary<string, string>
        {
            ["_rels/.rels"] = OpcWriter.Relationships([("rId1", "officeDocument", "xl/workbook.xml")]),
            ["xl/workbook.xml"] = $"<workbook {Namespaces}><sheets>" +
                                  string.Concat(_sheets.Select((s, i) => $"<sheet name=\"{OpcWriter.Escape(s.Name)}\" sheetId=\"{i + 1}\"{(s.Hidden ? " state=\"hidden\"" : "")} r:id=\"rId{i + 1}\"/>")) +
                                  "</sheets>" + DefinedNames + "</workbook>",
            ["xl/_rels/workbook.xml.rels"] = OpcWriter.Relationships(
                _sheets.Select((_, i) => ($"rId{i + 1}", "worksheet", $"worksheets/sheet{i + 1}.xml"))
                    .Append(("rIdS", "sharedStrings", "sharedStrings.xml"))
                    .Append(("rIdT", "styles", "styles.xml"))),
            ["xl/sharedStrings.xml"] = $"<sst {Namespaces} count=\"{_strings.Count}\" uniqueCount=\"{_strings.Count}\">" +
                                       string.Concat(_strings.Select(s => $"<si><t xml:space=\"preserve\">{OpcWriter.Escape(s)}</t></si>")) + "</sst>",
            ["xl/styles.xml"] = $"<styleSheet {Namespaces}>{StyleSheet}</styleSheet>",
        };
        for (var i = 0; i < _sheets.Count; i++)
            parts[$"xl/worksheets/sheet{i + 1}.xml"] = _sheets[i].Xml;
        parts["[Content_Types].xml"] = OpcWriter.ContentTypes(
            _sheets.Select((_, i) => ($"xl/worksheets/sheet{i + 1}.xml", "spreadsheetml.worksheet"))
                .Append(("xl/workbook.xml", "spreadsheetml.sheet.main"))
                .Append(("xl/sharedStrings.xml", "spreadsheetml.sharedStrings"))
                .Append(("xl/styles.xml", "spreadsheetml.styles")));
        OpcWriter.Save(path, parts, new Dictionary<string, byte[]>());
        return path;
    }
}
