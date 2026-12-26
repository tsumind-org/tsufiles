using TsuFiles.Core.Presets;
using TsuFiles.Core.Profiles;
using TsuFiles.Core.Settings;

namespace TsuFiles.Core.Tests;

/// <summary>Settings schema 80 (phiếu TG1 G3b): the local AI tools (Whisper, Upscayl, Ollama translation) are gone.</summary>
public class LocalAiRemovedTests
{
    [Fact]
    public void Version_79_settings_lose_the_local_AI_engines()
    {
        using var dir = new TempDir();
        File.WriteAllText(Path.Combine(dir.Path, "settings.json"),
            """
            { "schemaVersion": 79,
              "enginePriority": ["magick", "Whisper", "ffmpeg", "upscaler", "translator", "libreoffice"],
              "engineOwnCopies": { "whisper": "C:/whisper", "ffmpeg": "/opt/ffmpeg" },
              "notifiedEngineVersions": { "upscaler": "20251207", "ffmpeg": "8.0" },
              "preferredOllamaModel": "llama3.2" }
            """);

        var store = new UserDataStore(dir.Path);
        store.Load();

        Assert.Equal(["magick", "ffmpeg", "libreoffice"], store.Settings.EnginePriority);
        Assert.Equal(["ffmpeg"], store.Settings.EngineOwnCopies.Keys);
        Assert.Equal(["ffmpeg"], store.Settings.NotifiedEngineVersions.Keys);
        Assert.Equal(AppSettings.CurrentSchemaVersion, store.Settings.SchemaVersion);
    }
}
