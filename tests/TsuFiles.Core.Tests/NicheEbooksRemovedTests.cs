using TsuFiles.Core.Formats;
using TsuFiles.Core.Presets;
using TsuFiles.Core.Profiles;
using TsuFiles.Core.Settings;

namespace TsuFiles.Core.Tests;

/// <summary>
/// Settings schema 87 (Phase TG4 G4d): Kobo KEPUB, comic book archives (CBZ, CBR, CB7, CBT, CBC), HTMLZ / TXTZ and
/// Kindle Print Replica (AZW4) are no longer formats of TsuFiles. EPUB, MOBI, AZW3 and FB2 stay.
/// </summary>
public class NicheEbooksRemovedTests
{
    internal static readonly string[] RemovedPresets = ["to-kepub", "to-cbz"];

    internal static readonly string[] RemovedFormats = ["kepub", "cbz", "cbr", "cb7", "cbt", "cbc", "htmlz", "txtz", "azw4"];

    /// <summary>
    /// <paramref name="profiles"/> as schemas 82, 83, 86 and 87 leave them: <see cref="LivePhotoCreationRemovedTests.AsSchema86"/>,
    /// then without the KEPUB and CBZ slots. Written out here, never by the migration itself.
    /// </summary>
    internal static List<ToolbarProfile> AsSchema87(List<ToolbarProfile> profiles)
    {
        var result = LivePhotoCreationRemovedTests.AsSchema86(profiles);
        foreach (var profile in result)
        {
            profile.PresetIds.RemoveAll(RemovedPresets.Contains);
            profile.BackPresetIds?.RemoveAll(RemovedPresets.Contains);
        }
        return result;
    }

    private static Preset Made(string id) => new() { Id = id, Name = id[3..].ToUpperInvariant(), TargetFormat = id[3..] };

    [Fact]
    public void The_formats_are_gone_and_the_main_e_books_stay()
    {
        foreach (var id in RemovedFormats)
        {
            Assert.Null(FormatRegistry.FindById(id));
            Assert.Null(FormatRegistry.FindByExtension(id));
        }
        Assert.Equal("epub", FormatRegistry.Detect("novel.kepub.epub")?.Id); // a Kobo book is still an EPUB
        foreach (var id in new[] { "epub", "mobi", "azw3", "azw", "prc", "fb2" })
            Assert.NotNull(FormatRegistry.FindById(id));
    }

    [Fact]
    public void The_built_in_presets_and_extensions_leave_the_library_and_every_donut()
    {
        var presets = BuiltInData.CreatePresets();
        var profiles = BuiltInData.CreateProfiles();
        presets.AddRange(RemovedPresets.Select(Made));
        var ebooks = profiles.Single(p => p.Id == "ebooks");
        ebooks.PresetIds.Add("to-kepub");
        ebooks.Extensions.AddRange(["kepub.epub", "kepub", "cbz", "cbr", "cb7", "cbt", "cbc", "htmlz", "txtz", "azw4"]);
        profiles.Single(p => p.Id == "pdf").BackPresetIds!.Insert(2, "to-cbz");
        profiles.Insert(0, new ToolbarProfile { Id = "my-comics", Name = "Comics", Extensions = ["CBZ", "png"], PresetIds = ["to-cbz", "to-pdf"] });

        Assert.True(SettingsMigrations.ApplyToLibrary(86, presets, profiles));

        Assert.DoesNotContain(presets, p => RemovedPresets.Contains(p.Id));
        Assert.All(profiles, p =>
        {
            Assert.DoesNotContain(p.PresetIds, RemovedPresets.Contains);
            Assert.DoesNotContain(p.BackPresetIds ?? [], RemovedPresets.Contains);
        });
        var fresh = BuiltInData.CreateProfiles();
        Assert.Equal(fresh.Single(p => p.Id == "ebooks").PresetIds, ebooks.PresetIds);
        Assert.Equal(fresh.Single(p => p.Id == "ebooks").Extensions, ebooks.Extensions);
        Assert.Equal(fresh.Single(p => p.Id == "pdf").BackPresetIds, profiles.Single(p => p.Id == "pdf").BackPresetIds);
        var mine = profiles.Single(p => p.Id == "my-comics"); // the user's donut itself stays
        Assert.Equal(["to-pdf"], mine.PresetIds);
        Assert.Equal(["png"], mine.Extensions);
        Assert.False(SettingsMigrations.ApplyToLibrary(87, presets, profiles));
    }

    [Fact]
    public void The_users_own_preset_for_a_removed_format_stays()
    {
        var presets = BuiltInData.CreatePresets();
        presets.Add(new Preset { Id = "my-kobo", Name = "Kobo", TargetFormat = "kepub" });
        var profiles = BuiltInData.CreateProfiles();

        SettingsMigrations.ApplyToLibrary(86, presets, profiles);

        Assert.Contains(presets, p => p.Id == "my-kobo");
    }

    [Fact]
    public void A_library_from_before_schema_11_never_gets_kepub()
    {
        var presets = BuiltInData.CreatePresets();
        var profiles = BuiltInData.ProfilesSchema58();

        SettingsMigrations.ApplyToLibrary(10, presets, profiles);

        Assert.DoesNotContain(presets, p => RemovedPresets.Contains(p.Id));
        Assert.All(profiles, p =>
        {
            Assert.DoesNotContain(p.PresetIds, RemovedPresets.Contains);
            Assert.DoesNotContain(p.BackPresetIds ?? [], RemovedPresets.Contains);
        });
    }

    [Fact]
    public void A_new_library_has_none_of_them()
    {
        Assert.DoesNotContain(BuiltInData.CreatePresets(), p => RemovedPresets.Contains(p.Id));
        Assert.All(BuiltInData.CreateProfiles(), p =>
        {
            Assert.DoesNotContain(p.PresetIds, RemovedPresets.Contains);
            Assert.DoesNotContain(p.BackPresetIds ?? [], RemovedPresets.Contains);
            Assert.DoesNotContain(p.Extensions, e => SettingsMigrations.NicheEbookExtensions.Contains(e));
        });
    }

    [Fact]
    public void A_bundle_from_an_older_tsufiles_brings_none_of_them()
    {
        using var dir = new TempDir();
        var store = new UserDataStore(dir.Path);
        store.Load();
        var profiles = BuiltInData.ProfilesSchema58();
        profiles.Single(p => p.Id == "ebooks").Extensions.Add("cbz");
        var bundle = new PresetBundle { Presets = [.. RemovedPresets.Select(Made), new Preset { Id = "my-pdf", Name = "Mine", TargetFormat = "pdf" }], Profiles = profiles };
        var path = Path.Combine(dir.Path, "bundle.json");
        File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(bundle, TsuFilesJsonContext.Default.PresetBundle));

        store.Import(path);

        Assert.Contains(store.Presets, p => p.Id == "my-pdf");
        Assert.DoesNotContain(store.Presets, p => RemovedPresets.Contains(p.Id));
        Assert.All(store.Profiles, p =>
        {
            Assert.DoesNotContain(p.PresetIds, RemovedPresets.Contains);
            Assert.DoesNotContain(p.BackPresetIds ?? [], RemovedPresets.Contains);
            Assert.DoesNotContain(p.Extensions, e => SettingsMigrations.NicheEbookExtensions.Contains(e));
        });
    }
}
