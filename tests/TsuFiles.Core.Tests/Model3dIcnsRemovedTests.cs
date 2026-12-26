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
        Assert.Empty(store.Settings.TurnedOffFields); // schema 91: no page turns fields off any more
        Assert.Equal(AppSettings.CurrentSchemaVersion, store.Settings.SchemaVersion);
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
}
