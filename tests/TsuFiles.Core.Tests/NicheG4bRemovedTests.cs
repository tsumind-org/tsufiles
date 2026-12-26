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
    public void A_preset_file_with_the_old_fits_options_still_loads()
    {
        const string json = """[{ "id": "astro", "name": "Astro", "targetFormat": "tiff", "image": { "fitsTiff": "Stretched", "fitsDebayer": false } }]""";
        var presets = System.Text.Json.JsonSerializer.Deserialize(json, TsuFilesJsonContext.Default.ListPreset)!;
        Assert.Equal("tiff", Assert.Single(presets).TargetFormat);
    }
}
