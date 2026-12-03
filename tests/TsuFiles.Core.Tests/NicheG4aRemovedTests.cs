using TsuFiles.Core.Formats;
using TsuFiles.Core.Presets;
using TsuFiles.Core.Profiles;
using TsuFiles.Core.Settings;

namespace TsuFiles.Core.Tests;

/// <summary>
/// Settings schema 84 (Phase TG4 G4a): game packs (Minecraft, Modrinth), Tajima embroidery (DST), Garmin FIT activities
/// and ANSYS Workbench archives (WBPZ) are no longer formats TsuFiles converts.
/// </summary>
public class NicheG4aRemovedTests
{
    private static readonly string[] Presets = ["to-mcpack", "to-mcaddon", "to-mcworld", "to-mctemplate", "to-mrpack"];
    private static readonly string[] Extensions = ["mcpack", "mcaddon", "mcworld", "mctemplate", "mrpack", "dst", "fit", "wbpz"];

    [Fact]
    public void Built_in_game_pack_presets_and_the_removed_extensions_leave_every_donut()
    {
        var presets = BuiltInData.CreatePresets();
        // As schemas 62 to 83 had them: in the library after "TAR", on no donut unless the user put them there.
        var at = presets.FindIndex(p => p.Id == "to-tar") + 1;
        presets.InsertRange(at, Presets.Select(id => new Preset { Id = id, Name = id[3..].ToUpperInvariant(), TargetFormat = id[3..] }));
        presets.Add(new Preset { Id = "my-mcpack", Name = "My pack", TargetFormat = "mcpack" });
        var profiles = BuiltInData.CreateProfiles();
        profiles.Single(p => p.Id == "archives").Extensions.AddRange(["mcpack", "mrpack", "wbpz"]);
        profiles.Single(p => p.Id == "archives").BackPresetIds!.Add("to-mcpack");
        profiles.Single(p => p.Id == "vector").Extensions.Add("dst");
        profiles.Single(p => p.Id == "geo").Extensions.Add("FIT");

        Assert.True(SettingsMigrations.ApplyToLibrary(83, presets, profiles));

        Assert.DoesNotContain(presets, p => Presets.Contains(p.Id));
        Assert.Contains(presets, p => p.Id == "my-mcpack"); // the user's own preset stays, as with schemas 82 and 83
        Assert.All(profiles, p => Assert.DoesNotContain(p.PresetIds.Concat(p.BackPresetIds ?? []), Presets.Contains));
        Assert.All(profiles, p => Assert.DoesNotContain(p.Extensions, e => Extensions.Contains(e.ToLowerInvariant())));
        Assert.Equal(BuiltInData.CreateProfiles().Select(p => p.Id), profiles.Select(p => p.Id));
        Assert.False(SettingsMigrations.ApplyToLibrary(84, presets, profiles));
    }

    [Fact]
    public void A_library_from_before_these_formats_never_gets_them()
    {
        // As written with schema 31: schemas 32, 38, 47 and 62 brought them, schema 84 takes them away again.
        var presets = BuiltInData.CreatePresets();
        var profiles = BuiltInData.CreateProfiles();

        SettingsMigrations.ApplyToLibrary(31, presets, profiles);

        Assert.DoesNotContain(presets, p => Presets.Contains(p.Id));
        Assert.All(profiles, p => Assert.DoesNotContain(p.Extensions, Extensions.Contains));
        Assert.False(SettingsMigrations.ApplyToLibrary(31, presets, profiles)); // once only
    }

    [Fact]
    public void The_removed_formats_are_unknown()
    {
        foreach (var extension in Extensions)
            Assert.Null(FormatRegistry.FindByExtension(extension));
        Assert.DoesNotContain(BuiltInData.CreatePresets(), p => Presets.Contains(p.Id) || Extensions.Contains(p.TargetFormat));
        Assert.All(BuiltInData.CreateProfiles(), p => Assert.DoesNotContain(p.Extensions, Extensions.Contains));
    }

    [Fact]
    public void A_bundle_from_an_older_tsufiles_brings_no_game_packs()
    {
        using var dir = new TempDir();
        var store = new UserDataStore(dir.Path);
        store.Load();
        var profiles = BuiltInData.ProfilesSchema58();
        profiles.Single(p => p.Id == "archives").Extensions.Add("mcworld");
        var bundle = new PresetBundle
        {
            Presets = [new Preset { Id = "to-mrpack", Name = "MRPACK", TargetFormat = "mrpack" }, new Preset { Id = "my-pdf", Name = "Mine", TargetFormat = "pdf" }],
            Profiles = profiles,
        };
        var path = Path.Combine(dir.Path, "bundle.json");
        File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(bundle, TsuFilesJsonContext.Default.PresetBundle));

        store.Import(path);

        Assert.DoesNotContain(store.Presets, p => Presets.Contains(p.Id));
        Assert.Contains(store.Presets, p => p.Id == "my-pdf");
        Assert.All(store.Profiles, p => Assert.DoesNotContain(p.Extensions, Extensions.Contains));
    }
}
