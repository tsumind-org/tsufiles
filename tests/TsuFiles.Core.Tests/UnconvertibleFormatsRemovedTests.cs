using TsuFiles.Core.Formats;
using TsuFiles.Core.Presets;
using TsuFiles.Core.Profiles;
using TsuFiles.Core.Settings;

namespace TsuFiles.Core.Tests;

/// <summary>
/// Settings schema 89 (Phase TG4 G4f): the markup languages only Pandoc read and the e-books only calibre read have had no
/// engine since phiếu TG1; they are no formats of TsuFiles any more. Markdown, HTML, TXT, EPUB, MOBI, AZW3 and FB2 stay.
/// </summary>
public class UnconvertibleFormatsRemovedTests
{
    private static readonly string[] Ids =
        ["rst", "tex", "org", "adoc", "typ", "mediawiki", "dbk", "ipynb", "textile", "man", "opml", "chm", "lit", "lrf", "pdb",
         "pml", "rb", "snb", "tcr", "oeb"];

    private static readonly string[] Extensions = [.. Ids, "latex", "asciidoc", "wiki", "docbook", "opf"];

    private static readonly string[] RemovedPresets = ["to-mobi", "to-azw3"];

    /// <summary>The donuts of <paramref name="profiles"/> as schema 89 leaves them: no MOBI or AZW3 slots.</summary>
    internal static List<ToolbarProfile> AsSchema89(List<ToolbarProfile> profiles)
    {
        var result = NicheEbooksRemovedTests.AsSchema87(profiles);
        foreach (var profile in result)
        {
            profile.PresetIds.RemoveAll(RemovedPresets.Contains);
            profile.BackPresetIds?.RemoveAll(RemovedPresets.Contains);
        }
        return result;
    }

    [Fact]
    public void The_removed_formats_are_unknown_and_the_main_text_and_ebook_formats_stay()
    {
        foreach (var extension in Extensions)
        {
            Assert.Null(FormatRegistry.FindById(extension));
            Assert.Null(FormatRegistry.FindByExtension(extension));
        }
        foreach (var id in new[] { "txt", "md", "html", "mhtml", "epub", "mobi", "azw3", "azw", "prc", "fb2" })
            Assert.NotNull(FormatRegistry.FindById(id));
        Assert.All(BuiltInData.CreateProfiles(), p => Assert.DoesNotContain(p.Extensions, Extensions.Contains));
    }
}
