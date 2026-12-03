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
    public void The_mobi_and_azw3_presets_leave_the_library_and_every_donut()
    {
        var presets = BuiltInData.CreatePresets();
        presets.Add(new Preset { Id = "to-mobi", Name = "MOBI", TargetFormat = "mobi" });
        presets.Add(new Preset { Id = "to-azw3", Name = "AZW3", TargetFormat = "azw3" });
        presets.Add(new Preset { Id = "my-kindle", Name = "Kindle", TargetFormat = "azw3" });
        var profiles = BuiltInData.ProfilesSchema58();

        Assert.True(SettingsMigrations.ApplyToLibrary(88, presets, profiles));

        Assert.DoesNotContain(presets, p => RemovedPresets.Contains(p.Id));
        Assert.Contains(presets, p => p.Id == "my-kindle"); // the user's own stays and says no engine converts it
        Assert.All(profiles, p => Assert.DoesNotContain(p.PresetIds.Concat(p.BackPresetIds ?? []), RemovedPresets.Contains));
        Assert.False(FormatRegistry.Get("mobi").Writable);
        Assert.False(FormatRegistry.Get("azw3").Writable);
        Assert.DoesNotContain(BuiltInData.CreatePresets(), p => p.TargetFormat is "mobi" or "azw3");
    }

    [Fact]
    public void The_removed_extensions_leave_every_donut()
    {
        var presets = BuiltInData.CreatePresets();
        var profiles = BuiltInData.CreateProfiles();
        profiles.Single(p => p.Id == "text").Extensions.AddRange(["rst", "TEX", "org", "ipynb", "opml"]);
        profiles.Single(p => p.Id == "ebooks").Extensions.AddRange(["chm", "lit", "pdb", "opf"]);
        profiles.Insert(0, new ToolbarProfile { Id = "my-notes", Name = "Notes", Extensions = ["org", "md"] });

        Assert.True(SettingsMigrations.ApplyToLibrary(88, presets, profiles));

        Assert.All(profiles, p => Assert.DoesNotContain(p.Extensions, e => Extensions.Contains(e.ToLowerInvariant())));
        Assert.Equal(["md"], profiles.Single(p => p.Id == "my-notes").Extensions); // the user's donut itself stays
        foreach (var id in new[] { "text", "ebooks" })
            Assert.Equal(BuiltInData.CreateProfiles().Single(p => p.Id == id).Extensions, profiles.Single(p => p.Id == id).Extensions);
        Assert.False(SettingsMigrations.ApplyToLibrary(89, presets, profiles));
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

    [Fact]
    public void A_bundle_from_an_older_tsufiles_brings_none_of_them()
    {
        using var dir = new TempDir();
        var store = new UserDataStore(dir.Path);
        store.Load();
        var profiles = BuiltInData.ProfilesSchema58();
        profiles.Single(p => p.Id == "text").Extensions.AddRange(["rst", "tex", "adoc"]);
        profiles.Single(p => p.Id == "ebooks").Extensions.AddRange(["chm", "lrf"]);
        var bundle = new PresetBundle { Presets = [new Preset { Id = "my-md", Name = "Mine", TargetFormat = "md" }], Profiles = profiles };
        var path = Path.Combine(dir.Path, "bundle.json");
        File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(bundle, TsuFilesJsonContext.Default.PresetBundle));

        store.Import(path);

        Assert.Contains(store.Presets, p => p.Id == "my-md");
        Assert.All(store.Profiles, p => Assert.DoesNotContain(p.Extensions, Extensions.Contains));
    }
}
