using TsuFiles.Core.Formats;
using TsuFiles.Core.Presets;
using TsuFiles.Core.Profiles;
using TsuFiles.Core.Settings;

namespace TsuFiles.Core.Tests;

/// <summary>
/// Settings schema 82 (phiếu TG1 G3a-2): HWP and HWPX are no longer formats users convert. The HWPX writer and rhwp stay
/// as the built-in renderer of documents to PDF, one engine with the id "rhwp".
/// </summary>
public class HwpRemovedTests
{
    /// <summary>
    /// <paramref name="profiles"/> as schema 82 leaves them, written out here rather than by the migration: no HWP
    /// conversion on a donut, no HWP extension, and no built-in HWP donut left with nothing to sort.
    /// </summary>
    internal static List<ToolbarProfile> WithoutHwp(List<ToolbarProfile> profiles)
    {
        foreach (var profile in profiles)
        {
            profile.PresetIds.RemoveAll(id => id is "to-hwpx" or "to-hwp");
            profile.BackPresetIds?.RemoveAll(id => id is "to-hwpx" or "to-hwp");
            profile.Extensions.RemoveAll(e => e is "hwp" or "hwpx");
        }
        profiles.RemoveAll(p => p.Id == "hwp" && p.Extensions.Count == 0);
        return profiles;
    }

    [Fact]
    public void Version_81_settings_lose_the_hwp_engines_and_field()
    {
        using var dir = new TempDir();
        File.WriteAllText(Path.Combine(dir.Path, "settings.json"),
            """
            { "schemaVersion": 81,
              "enginePriority": ["magick", "markdown", "hwpx-writer", "rhwp", "H2Orestart", "jre", "libreoffice"],
              "engineOwnCopies": { "jre": "C:/java", "rhwp": "/opt/rhwp" },
              "notifiedEngineVersions": { "h2orestart": "0.7.1", "libreoffice": "25.8" },
              "turnedOffFields": ["cad", "HWP", "legacy"] }
            """);

        var store = new UserDataStore(dir.Path);
        store.Load();

        Assert.Equal(["magick", "markdown", "rhwp", "libreoffice"], store.Settings.EnginePriority);
        Assert.Equal(["rhwp"], store.Settings.EngineOwnCopies.Keys);
        Assert.Equal(["libreoffice"], store.Settings.NotifiedEngineVersions.Keys);
        Assert.Equal(["cad", "legacy"], store.Settings.TurnedOffFields);
        Assert.Equal(AppSettings.CurrentSchemaVersion, store.Settings.SchemaVersion);
    }

    [Fact]
    public void Built_in_hwp_presets_leave_every_donut_and_the_hwp_donut_goes()
    {
        var presets = BuiltInData.CreatePresets();
        presets.Add(new Preset { Id = "to-hwp", Name = "HWP", TargetFormat = "hwp" });
        presets.Add(new Preset { Id = "to-hwpx", NameKey = "preset.hwpx", TargetFormat = "hwpx" });
        presets.Add(new Preset { Id = "my-hwp", Name = "My HWP", TargetFormat = "hwp" });
        var profiles = BuiltInData.ProfilesSchema58();

        Assert.True(SettingsMigrations.ApplyToLibrary(81, presets, profiles));

        Assert.DoesNotContain(presets, p => p.Id is "to-hwpx" or "to-hwp");
        Assert.Contains(presets, p => p.Id == "my-hwp"); // the user's own preset stays, as with schema 79 and 81
        Assert.DoesNotContain(profiles, p => p.Id == "hwp");
        Assert.All(profiles, p => Assert.DoesNotContain(p.PresetIds.Concat(p.BackPresetIds ?? []), id => id is "to-hwpx" or "to-hwp"));
        Assert.Equal(UnconvertibleFormatsRemovedTests.AsSchema89(BuiltInData.ProfilesSchema58()).Select(p => p.Id), profiles.Select(p => p.Id));
        Assert.False(SettingsMigrations.ApplyToLibrary(82, presets, profiles));
    }

    [Fact]
    public void An_hwp_donut_with_the_users_own_extension_stays()
    {
        var presets = BuiltInData.CreatePresets();
        var profiles = BuiltInData.CreateProfiles();
        profiles.Add(new ToolbarProfile { Id = "hwp", NameKey = "profile.hwp", Extensions = ["hwp", "hwpx", "cell"], PresetIds = ["to-pdf", "to-hwp"] });

        Assert.True(SettingsMigrations.ApplyToLibrary(81, presets, profiles));

        var hwp = profiles.Single(p => p.Id == "hwp");
        Assert.Equal(["cell"], hwp.Extensions);
        Assert.Equal(["to-pdf"], hwp.PresetIds);
    }

    [Fact]
    public void Hwp_and_hwpx_are_unknown_formats()
    {
        Assert.Null(FormatRegistry.FindById("hwp"));
        Assert.Null(FormatRegistry.FindByExtension("hwpx"));
        Assert.DoesNotContain(FormatFields.All, f => f.Id == "hwp");
        Assert.DoesNotContain(BuiltInData.CreatePresets(), p => p.TargetFormat is "hwp" or "hwpx");
        Assert.DoesNotContain(BuiltInData.CreateProfiles(), p => p.Id == "hwp"
            || p.PresetIds.Concat(p.BackPresetIds ?? []).Any(id => id is "to-hwpx" or "to-hwp"));
        Assert.DoesNotContain(new AppSettings().EnginePriority, id => id is "hwpx-writer" or "h2orestart" or "jre");
    }

    [Fact]
    public void A_bundle_from_an_older_tsufiles_brings_no_hwp()
    {
        using var dir = new TempDir();
        var store = new UserDataStore(dir.Path);
        store.Load();
        var bundle = new PresetBundle
        {
            Presets = [new Preset { Id = "to-hwp", Name = "HWP", TargetFormat = "hwp" }, new Preset { Id = "my-pdf", Name = "Mine", TargetFormat = "pdf" }],
            Profiles = BuiltInData.ProfilesSchema58(),
        };
        var path = Path.Combine(dir.Path, "bundle.json");
        File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(bundle, TsuFilesJsonContext.Default.PresetBundle));

        store.Import(path);

        Assert.DoesNotContain(store.Presets, p => p.Id is "to-hwp" or "to-hwpx");
        Assert.Contains(store.Presets, p => p.Id == "my-pdf");
        Assert.DoesNotContain(store.Profiles, p => p.Id == "hwp");
        Assert.All(store.Profiles, p => Assert.DoesNotContain(p.Extensions, e => e is "hwp" or "hwpx"));
    }
}
