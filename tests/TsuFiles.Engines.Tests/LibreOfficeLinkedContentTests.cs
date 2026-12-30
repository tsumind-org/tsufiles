// The copy LibreOffice gets has no links to content outside the document (LinkedContent); the user's file stays as
// it is. No LibreOffice needed: LibreOfficeProfileTests convert such documents for real.

using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using TsuFiles.Core.Conversion;
using TsuFiles.Engines.Infrastructure;
using TsuFiles.Engines.Office;

namespace TsuFiles.Engines.Tests;

public class LibreOfficeLinkedContentTests(EngineFixture fx) : IClassFixture<EngineFixture>
{
    [Fact]
    public void Office_open_xml_loses_its_external_relationships_but_keeps_hyperlinks()
    {
        var folder = fx.NewFolder();
        var docx = Path.Combine(folder, "links.docx");
        Package(docx, new()
        {
            ["[Content_Types].xml"] = "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"/>",
            ["word/document.xml"] = "<w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"/>",
            ["word/_rels/document.xml.rels"] = """
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/image" Target="media/image1.png"/>
                <Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/image" Target="file:///C:/Users/someone/Pictures/id-card.jpg" TargetMode="External"/>
                <Relationship Id="rId3" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/image" Target="\\127.0.0.1\nonexistent\x.png" TargetMode="External"/>
                <Relationship Id="rId4" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/oleObject" Target="../outside/sheet.xlsx" TargetMode="external"/>
                <Relationship Id="rId5" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/hyperlink" Target="https://example.com/" TargetMode="External"/>
                </Relationships>
                """,
            ["word/_rels/settings.xml.rels"] = """
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/attachedTemplate" Target="http://127.0.0.1:9/t.dotm" TargetMode="External"/>
                </Relationships>
                """,
            ["word/media/image1.png"] = "picture",
        });
        var original = Hash(docx);

        var copy = LinkedContent.Strip(docx, folder);

        Assert.NotNull(copy);
        Assert.Equal("links.docx", Path.GetFileName(copy));
        Assert.NotEqual(folder, Path.GetDirectoryName(copy));
        Assert.Equal(original, Hash(docx));
        var parts = Read(copy);
        Assert.Contains("rId1", parts["word/_rels/document.xml.rels"]);
        Assert.Contains("https://example.com/", parts["word/_rels/document.xml.rels"]);
        Assert.DoesNotContain("id-card", parts["word/_rels/document.xml.rels"]);
        Assert.DoesNotContain("127.0.0.1", parts["word/_rels/document.xml.rels"]);
        Assert.DoesNotContain("outside", parts["word/_rels/document.xml.rels"]);
        Assert.DoesNotContain("attachedTemplate", parts["word/_rels/settings.xml.rels"]);
        Assert.Equal("picture", parts["word/media/image1.png"]);
        Assert.Equal(5, parts.Count);
    }

    [Fact]
    public void Document_without_links_is_used_as_it_is()
    {
        var folder = fx.NewFolder();
        var docx = Path.Combine(folder, "plain.docx");
        Package(docx, new()
        {
            ["[Content_Types].xml"] = "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"/>",
            ["word/_rels/document.xml.rels"] = """
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/hyperlink" Target="https://example.com/" TargetMode="External"/>
                </Relationships>
                """,
        });
        var rtf = Path.Combine(folder, "plain.rtf");
        File.WriteAllText(rtf, @"{\rtf1\ansi Hello {\field{\*\fldinst PAGE}{\fldrslt 1}}\par}");
        var doc = Path.Combine(folder, "old.doc");
        File.WriteAllBytes(doc, [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1, 0, 0]);

        Assert.Null(LinkedContent.Strip(docx, folder));
        Assert.Null(LinkedContent.Strip(rtf, folder));
        Assert.Null(LinkedContent.Strip(doc, folder));
    }

    private const string OdfNamespaces =
        "xmlns:office=\"urn:oasis:names:tc:opendocument:xmlns:office:1.0\" xmlns:text=\"urn:oasis:names:tc:opendocument:xmlns:text:1.0\" " +
        "xmlns:draw=\"urn:oasis:names:tc:opendocument:xmlns:drawing:1.0\" xmlns:script=\"urn:oasis:names:tc:opendocument:xmlns:script:1.0\" " +
        "xmlns:xlink=\"http://www.w3.org/1999/xlink\"";

    [Fact]
    public void OpenDocument_loses_addresses_outside_the_package()
    {
        var folder = fx.NewFolder();
        var odt = Path.Combine(folder, "links.odt");
        Package(odt, new()
        {
            ["mimetype"] = "application/vnd.oasis.opendocument.text",
            ["content.xml"] = $"""
                <office:document-content {OdfNamespaces}>
                <office:scripts><office:event-listeners><script:event-listener script:event-name="dom:load" xlink:href="vnd.sun.star.script:Standard.Module1.Run?language=Basic&amp;location=document"/></office:event-listeners></office:scripts>
                <office:body><office:text>
                <text:p><draw:frame><draw:image xlink:href="Pictures/inside.png"/></draw:frame></text:p>
                <text:p><draw:frame><draw:image xlink:href="./Object 1"/></draw:frame></text:p>
                <text:p><draw:frame><draw:image xlink:href="../outside/secret.png"/></draw:frame></text:p>
                <text:p><draw:frame><draw:image xlink:href="next-to-it.png"/></draw:frame></text:p>
                <text:p><draw:frame><draw:image xlink:href="file:///C:/Users/someone/secret.png"/></draw:frame></text:p>
                <text:p><draw:frame><draw:image xlink:href="\\127.0.0.1\share\x.png"/></draw:frame></text:p>
                <text:section text:name="S"><text:section-source xlink:href="http://127.0.0.1:9/s.odt"/></text:section>
                <text:p><text:a xlink:href="https://example.com/">site</text:a></text:p>
                </office:text></office:body></office:document-content>
                """,
            ["styles.xml"] = $"""<office:document-styles {OdfNamespaces}><office:styles><draw:fill-image draw:name="F" xlink:href="https://example.test/fill.png"/></office:styles></office:document-styles>""",
            ["Pictures/inside.png"] = "picture",
            ["Object 1/content.xml"] = $"<office:document-content {OdfNamespaces}/>",
        });

        var copy = LinkedContent.Strip(odt, folder);

        Assert.NotNull(copy);
        var parts = Read(copy);
        var content = parts["content.xml"];
        Assert.Contains("Pictures/inside.png", content);
        Assert.Contains("./Object 1", content);
        Assert.Contains("vnd.sun.star.script:Standard.Module1.Run", content);
        Assert.Contains("https://example.com/", content);
        foreach (var gone in new[] { "secret.png", "next-to-it.png", "127.0.0.1" })
            Assert.DoesNotContain(gone, content);
        Assert.DoesNotContain("example.test", parts["styles.xml"]);
        Assert.Equal("application/vnd.oasis.opendocument.text", parts["mimetype"]);
        using var zip = ZipFile.OpenRead(copy);
        Assert.Equal("mimetype", zip.Entries[0].FullName); // still first and stored, the OpenDocument signature
        Assert.Equal(zip.Entries[0].Length, zip.Entries[0].CompressedLength);
    }

    [Fact]
    public void Parts_over_the_xml_limits_are_refused_before_they_are_loaded()
    {
        var folder = fx.NewFolder();
        var deep = string.Concat(Enumerable.Repeat("<a>", BoundedXml.MaxElementDepth + 1)) + string.Concat(Enumerable.Repeat("</a>", BoundedXml.MaxElementDepth + 1));
        var docx = Path.Combine(folder, "deep.docx");
        Package(docx, new() { ["_rels/.rels"] = deep });
        var odt = Path.Combine(folder, "deep.odt");
        Package(odt, new() { ["mimetype"] = "application/vnd.oasis.opendocument.text", ["content.xml"] = deep });

        foreach (var input in new[] { docx, odt })
        {
            var refused = Assert.Throws<ConversionRefusedException>(() => LinkedContent.Strip(input, folder));
            Assert.Equal("error.document_too_large", refused.ErrorKey);
        }
    }

    [Fact]
    public void Rtf_include_picture_fields_are_renamed_and_their_result_stays()
    {
        var folder = fx.NewFolder();
        var rtf = Path.Combine(folder, "pictures.rtf");
        File.WriteAllText(rtf, """
            {\rtf1\ansi INCLUDEPICTURE in the text\par
            {\field{\*\fldinst {\b INCLUDEPICTURE "\\\\127.0.0.1\\share\\x.png" \\d}}{\fldrslt cached}}\par
            {\field{\*\fldinst includepicture "../outside/secret.png"}{\fldrslt}}\par}
            """, Encoding.Latin1);

        var copy = LinkedContent.Strip(rtf, folder);

        Assert.NotNull(copy);
        var text = File.ReadAllText(copy, Encoding.Latin1);
        Assert.StartsWith(@"{\rtf1\ansi INCLUDEPICTURE in the text\par", text);
        Assert.Single(Regex.Matches(text, "INCLUDEPICTURE", RegexOptions.IgnoreCase)); // the one in the text
        Assert.Contains("{\\fldrslt cached}", text);
        Assert.Contains("TSUFILESREMOVED", text);
    }

    private static void Package(string path, Dictionary<string, string> parts)
    {
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var (name, text) in parts)
        {
            var level = name == "mimetype" ? CompressionLevel.NoCompression : CompressionLevel.Optimal;
            using var writer = new StreamWriter(zip.CreateEntry(name, level).Open(), new UTF8Encoding(false));
            writer.Write(text);
        }
    }

    private static Dictionary<string, string> Read(string path)
    {
        using var zip = ZipFile.OpenRead(path);
        return zip.Entries.ToDictionary(e => e.FullName, e => new StreamReader(e.Open()).ReadToEnd());
    }

    private static string Hash(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
}
