using TsuFiles.Core.Presets;
using TsuFiles.Core.Profiles;
using TsuFiles.Core.Settings;

namespace TsuFiles.Core.Tests;

/// <summary>
/// Settings schema 86 (Phase TG4 G4c): making a Live / Motion Photo of a video clip is no longer a feature of TsuFiles.
/// Taking the video out of one ("Extract Live/Motion Photo video") stays.
/// </summary>
public class LivePhotoCreationRemovedTests
{
    internal static readonly string[] Removed = ["live-photo-iphone", "motion-photo-android"];

    /// <summary>
    /// <paramref name="profiles"/> as schemas 82, 83 and 86 leave them: <see cref="Model3dIcnsRemovedTests.AsSchema83"/>,
    /// then without the Live / Motion Photo slots. Written out here, never by the migration itself.
    /// </summary>
    internal static List<ToolbarProfile> AsSchema86(List<ToolbarProfile> profiles)
    {
        var result = Model3dIcnsRemovedTests.AsSchema83(profiles);
        foreach (var profile in result)
        {
            profile.PresetIds.RemoveAll(Removed.Contains);
            profile.BackPresetIds?.RemoveAll(Removed.Contains);
        }
        return result;
    }

    private static Preset Made(string id) => new() { Id = id, NameKey = "preset." + id.Replace('-', '_'), TargetFormat = "jpg" };

    [Fact]
    public void The_built_in_presets_leave_the_library_and_every_donut()
    {
        var presets = BuiltInData.CreatePresets();
        var profiles = BuiltInData.CreateProfiles();
        presets.InsertRange(presets.FindIndex(p => p.Id == "extract-motion") + 1, Removed.Select(Made));
        var video = profiles.Single(p => p.Id == "video");
        video.BackPresetIds!.InsertRange(5, Removed);
        profiles.Insert(0, new ToolbarProfile { Id = "my-clips", Name = "Clips", Extensions = ["mp4"], PresetIds = ["motion-photo-android", "to-gif"] });

        Assert.True(SettingsMigrations.ApplyToLibrary(85, presets, profiles));

        Assert.DoesNotContain(presets, p => Removed.Contains(p.Id));
        Assert.All(profiles, p =>
        {
            Assert.DoesNotContain(p.PresetIds, Removed.Contains);
            Assert.DoesNotContain(p.BackPresetIds ?? [], Removed.Contains);
        });
        Assert.Equal(BuiltInData.CreateProfiles().Single(p => p.Id == "video").BackPresetIds, video.BackPresetIds);
        Assert.Equal(["to-gif"], profiles.Single(p => p.Id == "my-clips").PresetIds); // the user's donut itself stays
        Assert.Contains(presets, p => p.Id == "extract-motion");
        Assert.False(SettingsMigrations.ApplyToLibrary(86, presets, profiles));
    }

    [Fact]
    public void A_library_from_before_schema_31_never_gets_them()
    {
        var presets = BuiltInData.CreatePresets();
        var profiles = BuiltInData.ProfilesSchema58();

        SettingsMigrations.ApplyToLibrary(30, presets, profiles);

        Assert.DoesNotContain(presets, p => Removed.Contains(p.Id));
        Assert.All(profiles, p => Assert.DoesNotContain(p.BackPresetIds ?? [], Removed.Contains));
    }

    [Fact]
    public void A_new_library_has_none_of_them_and_keeps_extracting_the_video()
    {
        Assert.DoesNotContain(BuiltInData.CreatePresets(), p => Removed.Contains(p.Id));
        Assert.All(BuiltInData.CreateProfiles(), p => Assert.DoesNotContain(p.BackPresetIds ?? [], Removed.Contains));
        Assert.True(Assert.Single(BuiltInData.MotionPhotoPresets()).ExtractsMotionOf("jpg"));
    }

    [Fact]
    public void A_bundle_from_an_older_tsufiles_brings_none_of_them()
    {
        using var dir = new TempDir();
        var store = new UserDataStore(dir.Path);
        store.Load();
        var profiles = BuiltInData.ProfilesSchema58();
        var bundle = new PresetBundle { Presets = [.. Removed.Select(Made), new Preset { Id = "my-pdf", Name = "Mine", TargetFormat = "pdf" }], Profiles = profiles };
        var path = Path.Combine(dir.Path, "bundle.json");
        File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(bundle, TsuFilesJsonContext.Default.PresetBundle));

        store.Import(path);

        Assert.Contains(store.Presets, p => p.Id == "my-pdf");
        Assert.DoesNotContain(store.Presets, p => Removed.Contains(p.Id));
        Assert.All(store.Profiles, p => Assert.DoesNotContain(p.BackPresetIds ?? [], Removed.Contains));
    }

    [Fact]
    public void A_preset_file_with_the_old_live_photo_options_still_loads_as_a_still_frame()
    {
        const string json = """
            [{ "id": "mine", "name": "Mine", "targetFormat": "jpg",
               "media": { "livePhoto": "Apple", "livePhotoStart": 2.5, "livePhotoLength": 2, "livePhotoCover": 0.5 } }]
            """;
        var preset = Assert.Single(System.Text.Json.JsonSerializer.Deserialize(json, TsuFilesJsonContext.Default.ListPreset)!);
        Assert.Equal("jpg", preset.TargetFormat);
        Assert.False(preset.SavesFramesOf("mp4"));
        Assert.False(preset.ExtractsMotionOf("mp4"));
    }
}
