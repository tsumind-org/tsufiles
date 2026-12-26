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
