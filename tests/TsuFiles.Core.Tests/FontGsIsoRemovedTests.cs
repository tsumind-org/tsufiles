using TsuFiles.Core.Formats;
using TsuFiles.Core.Presets;
using TsuFiles.Core.Profiles;
using TsuFiles.Core.Settings;

namespace TsuFiles.Core.Tests;

/// <summary>Settings schema 81 (phiếu TG1 G3b): fonts, Ghostscript (EPS / PostScript) and writing ISO images are gone.</summary>
public class FontGsIsoRemovedTests
{
    [Fact]
    public void Version_80_settings_lose_the_engines_and_the_fonts_field()
    {
        using var dir = new TempDir();
        File.WriteAllText(Path.Combine(dir.Path, "settings.json"),
            """
            { "schemaVersion": 80,
              "enginePriority": ["magick", "Font", "ffmpeg", "ghostscript", "iso", "libreoffice"],
              "engineOwnCopies": { "ghostscript": "C:/gs", "ffmpeg": "/opt/ffmpeg" },
              "notifiedEngineVersions": { "ghostscript": "10.08.0", "ffmpeg": "8.0" },
              "turnedOffFields": ["cad", "Font", "legacy"] }
            """);

        var store = new UserDataStore(dir.Path);
        store.Load();

        Assert.Equal(["magick", "ffmpeg", "libreoffice"], store.Settings.EnginePriority);
        Assert.Equal(["ffmpeg"], store.Settings.EngineOwnCopies.Keys);
        Assert.Equal(["ffmpeg"], store.Settings.NotifiedEngineVersions.Keys);
        Assert.Empty(store.Settings.TurnedOffFields); // schema 91: no page turns fields off any more
        Assert.Equal(AppSettings.CurrentSchemaVersion, store.Settings.SchemaVersion);
    }

    [Fact]
    public void Iso_images_are_read_but_not_written_and_fonts_eps_and_postscript_are_unknown()
    {
        Assert.False(FormatRegistry.Get("iso").Writable);
        Assert.Null(FormatRegistry.FindById("ttf"));
        Assert.Null(FormatRegistry.FindById("eps"));
        Assert.Null(FormatRegistry.FindByExtension("ps"));
        Assert.DoesNotContain(FormatFields.All, f => f.Id == "font");
        Assert.False(BuiltInData.AcceptsFolders(new Preset { TargetFormat = "iso", Archive = { CombineIntoOne = true } }));
        Assert.True(BuiltInData.AcceptsFolders(new Preset { TargetFormat = "zip", Archive = { CombineIntoOne = true } }));
    }
}
