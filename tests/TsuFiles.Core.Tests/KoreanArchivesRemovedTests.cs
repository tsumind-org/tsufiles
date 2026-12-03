using TsuFiles.Core.Formats;
using TsuFiles.Core.Presets;
using TsuFiles.Core.Profiles;
using TsuFiles.Core.Settings;

namespace TsuFiles.Core.Tests;

/// <summary>
/// Settings schema 88 (Phase TG4 G4e): the Korean ALZip archives (ALZ, EGG) are no longer formats TsuFiles unpacks.
/// ZIP, 7Z, RAR, TAR and the other archives 7-Zip reads stay.
/// </summary>
public class KoreanArchivesRemovedTests
{
    private static readonly string[] Extensions = ["alz", "egg"];

    [Fact]
    public void The_removed_extensions_leave_every_donut()
    {
        var presets = BuiltInData.CreatePresets();
        var profiles = BuiltInData.CreateProfiles();
        profiles.Single(p => p.Id == "archives").Extensions.AddRange(["alz", "EGG"]);
        profiles.Insert(0, new ToolbarProfile { Id = "my-korean", Name = "Korean", Extensions = ["egg", "zip"] });

        Assert.True(SettingsMigrations.ApplyToLibrary(87, presets, profiles));

        Assert.All(profiles, p => Assert.DoesNotContain(p.Extensions, e => Extensions.Contains(e.ToLowerInvariant())));
        Assert.Equal(["zip"], profiles.Single(p => p.Id == "my-korean").Extensions); // the user's donut itself stays
        Assert.Equal(BuiltInData.CreateProfiles().Single(p => p.Id == "archives").Extensions,
            profiles.Single(p => p.Id == "archives").Extensions);
        Assert.False(SettingsMigrations.ApplyToLibrary(88, presets, profiles));
    }

    [Fact]
    public void The_removed_formats_are_unknown_and_the_main_archives_stay()
    {
        foreach (var extension in Extensions)
        {
            Assert.Null(FormatRegistry.FindById(extension));
            Assert.Null(FormatRegistry.FindByExtension(extension));
        }
        foreach (var id in new[] { "zip", "7z", "rar", "tar", "tgz", "lz" })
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
        profiles.Single(p => p.Id == "archives").Extensions.AddRange(["alz", "egg"]);
        var bundle = new PresetBundle { Presets = [new Preset { Id = "my-zip", Name = "Mine", TargetFormat = "zip" }], Profiles = profiles };
        var path = Path.Combine(dir.Path, "bundle.json");
        File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(bundle, TsuFilesJsonContext.Default.PresetBundle));

        store.Import(path);

        Assert.Contains(store.Presets, p => p.Id == "my-zip");
        Assert.All(store.Profiles, p => Assert.DoesNotContain(p.Extensions, Extensions.Contains));
    }
}
