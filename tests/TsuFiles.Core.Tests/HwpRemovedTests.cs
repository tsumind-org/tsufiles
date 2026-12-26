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
        Assert.Empty(store.Settings.TurnedOffFields); // schema 91: no page turns fields off any more
        Assert.Equal(AppSettings.CurrentSchemaVersion, store.Settings.SchemaVersion);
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
}
