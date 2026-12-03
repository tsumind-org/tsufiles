using TsuFiles.Core.Formats;
using TsuFiles.Core.Presets;
using TsuFiles.Core.Profiles;
using TsuFiles.Core.Settings;

namespace TsuFiles.Core.Tests;

/// <summary>
/// Settings schema 85 (Phase TG4 G4b): specialist pictures with readers of their own (FITS astronomy, DICOM medical scans,
/// Krita KRA, iPhone LIVP packages) and Kodak Photo CD are no longer formats TsuFiles converts.
/// </summary>
public class NicheG4bRemovedTests
{
    private static readonly string[] Extensions = ["fits", "fts", "dcm", "dicom", "kra", "kra~", "livp", "pcd"];

    [Fact]
    public void The_removed_extensions_leave_every_donut()
    {
        var presets = BuiltInData.CreatePresets();
        var profiles = BuiltInData.CreateProfiles();
        profiles.Single(p => p.Id == "images").Extensions.AddRange(["fits", "DCM", "kra~", "livp", "pcd"]);
        profiles.Insert(0, new ToolbarProfile { Id = "my-astro", Name = "Astro", Extensions = ["fts", "png"] });

        Assert.True(SettingsMigrations.ApplyToLibrary(84, presets, profiles));

        Assert.All(profiles, p => Assert.DoesNotContain(p.Extensions, e => Extensions.Contains(e.ToLowerInvariant())));
        Assert.Equal(["png"], profiles.Single(p => p.Id == "my-astro").Extensions); // the user's donut itself stays
        Assert.False(SettingsMigrations.ApplyToLibrary(85, presets, profiles));
    }

    [Fact]
    public void A_library_from_before_these_formats_never_gets_them()
    {
        // As written with schema 28: schemas 29, 43, 61 and 66 brought them, schema 85 takes them away again.
        var presets = BuiltInData.CreatePresets();
        var profiles = BuiltInData.ProfilesSchema58();

        SettingsMigrations.ApplyToLibrary(28, presets, profiles);

        Assert.All(profiles, p => Assert.DoesNotContain(p.Extensions, Extensions.Contains));
    }

    [Fact]
    public void The_removed_formats_are_unknown()
    {
        foreach (var extension in Extensions)
            Assert.Null(FormatRegistry.FindByExtension(extension));
        Assert.Null(FormatRegistry.Detect("sketch.kra~"));
        Assert.Null(FormatRegistry.Detect("scan.dicom"));
        Assert.DoesNotContain("livp", MediaOptions.MotionPhotoSources);
        Assert.All(BuiltInData.CreateProfiles(), p => Assert.DoesNotContain(p.Extensions, Extensions.Contains));
    }

    [Fact]
    public void A_bundle_from_an_older_tsufiles_brings_none_of_them()
    {
        using var dir = new TempDir();
        var store = new UserDataStore(dir.Path);
        store.Load();
        var profiles = BuiltInData.ProfilesSchema58();
        profiles.Single(p => p.Id == "images").Extensions.AddRange(["dcm", "livp"]);
        var bundle = new PresetBundle { Presets = [new Preset { Id = "my-pdf", Name = "Mine", TargetFormat = "pdf" }], Profiles = profiles };
        var path = Path.Combine(dir.Path, "bundle.json");
        File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(bundle, TsuFilesJsonContext.Default.PresetBundle));

        store.Import(path);

        Assert.Contains(store.Presets, p => p.Id == "my-pdf");
        Assert.All(store.Profiles, p => Assert.DoesNotContain(p.Extensions, Extensions.Contains));
    }

    [Fact]
    public void A_preset_file_with_the_old_fits_options_still_loads()
    {
        const string json = """[{ "id": "astro", "name": "Astro", "targetFormat": "tiff", "image": { "fitsTiff": "Stretched", "fitsDebayer": false } }]""";
        var presets = System.Text.Json.JsonSerializer.Deserialize(json, TsuFilesJsonContext.Default.ListPreset)!;
        Assert.Equal("tiff", Assert.Single(presets).TargetFormat);
    }
}
