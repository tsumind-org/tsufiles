using TsuFiles.Core.Formats;
using TsuFiles.Core.Presets;
using TsuFiles.Core.Profiles;
using TsuFiles.Core.Settings;

namespace TsuFiles.Core.Tests;

/// <summary>
/// Settings schema 83 (Phase TG3 G3c): 3D models (GLB, glTF, STL, OBJ, 3MF, PLY, FBX), pictures to 3D relief and macOS
/// icons (ICNS) are no longer formats TsuFiles converts.
/// </summary>
public class Model3dIcnsRemovedTests
{
    private static readonly string[] Presets = ["to-glb", "to-gltf", "to-stl", "to-obj", "to-3mf", "to-ply", "to-icns"];
    private static readonly string[] Extensions = ["glb", "gltf", "stl", "obj", "3mf", "ply", "fbx", "icns"];

    /// <summary>
    /// <paramref name="profiles"/> as schema 83 leaves them, written out here rather than by the migration: no 3D or
    /// ICNS conversion on a donut, none of their extensions, and no built-in 3D donut left with nothing to sort.
    /// </summary>
    internal static List<ToolbarProfile> Without3dIcns(List<ToolbarProfile> profiles)
    {
        foreach (var profile in profiles)
        {
            profile.PresetIds.RemoveAll(Presets.Contains);
            profile.BackPresetIds?.RemoveAll(Presets.Contains);
            profile.Extensions.RemoveAll(Extensions.Contains);
        }
        profiles.RemoveAll(p => p.Id == "models" && p.Extensions.Count == 0);
        return profiles;
    }

    /// <summary>The schema 58 layout as the schemas since leave it: no HWP (82), no 3D models and ICNS (83).</summary>
    internal static List<ToolbarProfile> AsSchema83(List<ToolbarProfile> profiles) =>
        Without3dIcns(HwpRemovedTests.WithoutHwp(profiles));

    [Fact]
    public void Version_82_settings_lose_the_3d_and_icns_engines_and_the_3d_field()
    {
        using var dir = new TempDir();
        File.WriteAllText(Path.Combine(dir.Path, "settings.json"),
            """
            { "schemaVersion": 82,
              "enginePriority": ["magick", "vector", "ICNS", "cad", "model3d", "image3d", "geo", "libreoffice"],
              "engineOwnCopies": { "model3d": "/opt/m", "libreoffice": "/opt/lo" },
              "notifiedEngineVersions": { "icns": "1.0", "libreoffice": "25.8" },
              "turnedOffFields": ["cad", "Model3D", "legacy"] }
            """);

        var store = new UserDataStore(dir.Path);
        store.Load();

        Assert.Equal(["magick", "vector", "cad", "geo", "libreoffice"], store.Settings.EnginePriority);
        Assert.Equal(["libreoffice"], store.Settings.EngineOwnCopies.Keys);
        Assert.Equal(["libreoffice"], store.Settings.NotifiedEngineVersions.Keys);
        Assert.Equal(["cad", "legacy"], store.Settings.TurnedOffFields);
        Assert.Equal(AppSettings.CurrentSchemaVersion, store.Settings.SchemaVersion);
    }

    [Fact]
    public void Built_in_3d_and_icns_presets_leave_every_donut_and_the_3d_donut_goes()
    {
        var presets = BuiltInData.CreatePresets();
        // As schemas 15 to 82 had them (glTF on no donut, ICNS on the back of the vector one).
        presets.AddRange(Presets.Select(id => new Preset { Id = id, Name = id[3..].ToUpperInvariant(), TargetFormat = id[3..] }));
        presets.Add(new Preset { Id = "my-stl", Name = "My STL", TargetFormat = "stl" });
        var profiles = HwpRemovedTests.WithoutHwp(BuiltInData.ProfilesSchema58());
        profiles.Single(p => p.Id == "images").Extensions.Add("icns");

        Assert.True(SettingsMigrations.ApplyToLibrary(82, presets, profiles));

        Assert.DoesNotContain(presets, p => Presets.Contains(p.Id));
        Assert.Contains(presets, p => p.Id == "my-stl"); // the user's own preset stays, as with schemas 79 to 82
        Assert.DoesNotContain(profiles, p => p.Id == "models");
        Assert.All(profiles, p => Assert.DoesNotContain(p.PresetIds.Concat(p.BackPresetIds ?? []), Presets.Contains));
        Assert.All(profiles, p => Assert.DoesNotContain(p.Extensions, Extensions.Contains));
        Assert.Equal(AsSchema83(BuiltInData.ProfilesSchema58()).Select(p => p.Id), profiles.Select(p => p.Id));
        Assert.False(SettingsMigrations.ApplyToLibrary(83, presets, profiles));
    }

    [Fact]
    public void A_3d_donut_with_the_users_own_extension_stays()
    {
        var presets = BuiltInData.CreatePresets();
        var profiles = BuiltInData.CreateProfiles();
        profiles.Add(new ToolbarProfile { Id = "models", NameKey = "profile.models", Extensions = ["glb", "stl", "step"], PresetIds = ["to-png", "to-stl"] });

        Assert.True(SettingsMigrations.ApplyToLibrary(82, presets, profiles));

        var models = profiles.Single(p => p.Id == "models");
        Assert.Equal(["step"], models.Extensions);
        Assert.Equal(["to-png"], models.PresetIds);
    }

    [Fact]
    public void A_library_from_before_3d_models_never_gets_them()
    {
        // As written with schema 14: schema 15 brought the 3D presets and donut, schema 83 takes them away again.
        var presets = BuiltInData.CreatePresets();
        var profiles = BuiltInData.ProfilesSchema58().Where(p => p.Id is not ("models" or "geo")).ToList();

        Assert.True(SettingsMigrations.ApplyToLibrary(14, presets, profiles));

        Assert.DoesNotContain(presets, p => Presets.Contains(p.Id));
        var ids = profiles.Select(p => p.Id).ToList();
        Assert.DoesNotContain("models", ids);
        Assert.Equal(ids.IndexOf("data") + 1, ids.IndexOf("geo"));
        Assert.False(SettingsMigrations.ApplyToLibrary(14, presets, profiles)); // once only
    }

    [Fact]
    public void Model3d_and_icns_are_unknown_formats()
    {
        foreach (var extension in Extensions)
            Assert.Null(FormatRegistry.FindByExtension(extension));
        Assert.DoesNotContain(FormatFields.All, f => f.Id == "model3d");
        Assert.DoesNotContain(BuiltInData.CreatePresets(), p => Extensions.Contains(p.TargetFormat));
        Assert.DoesNotContain(BuiltInData.CreateProfiles(), p => p.Id == "models"
            || p.PresetIds.Concat(p.BackPresetIds ?? []).Any(Presets.Contains));
        Assert.DoesNotContain(new AppSettings().EnginePriority, id => id is "model3d" or "image3d" or "icns");
    }

    [Fact]
    public void A_bundle_from_an_older_tsufiles_brings_no_3d_or_icns()
    {
        using var dir = new TempDir();
        var store = new UserDataStore(dir.Path);
        store.Load();
        var bundle = new PresetBundle
        {
            Presets = [new Preset { Id = "to-glb", Name = "GLB", TargetFormat = "glb" }, new Preset { Id = "my-pdf", Name = "Mine", TargetFormat = "pdf" }],
            Profiles = BuiltInData.ProfilesSchema58(),
        };
        var path = Path.Combine(dir.Path, "bundle.json");
        File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(bundle, TsuFilesJsonContext.Default.PresetBundle));

        store.Import(path);

        Assert.DoesNotContain(store.Presets, p => Presets.Contains(p.Id));
        Assert.Contains(store.Presets, p => p.Id == "my-pdf");
        Assert.DoesNotContain(store.Profiles, p => p.Id == "models");
        Assert.All(store.Profiles, p => Assert.DoesNotContain(p.Extensions, Extensions.Contains));
    }
}
