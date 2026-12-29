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
              "enginePriority": ["magick", "Whisper", "tesseract", "upscaler", "translator", "libreoffice"],
              "engineOwnCopies": { "whisper": "C:/whisper", "tesseract": "/opt/tesseract" },
              "notifiedEngineVersions": { "upscaler": "20251207", "tesseract": "5.5" },
              "preferredOllamaModel": "llama3.2" }
            """);

        var store = new UserDataStore(dir.Path);
        store.Load();

        Assert.Equal(["magick", "tesseract", "libreoffice"], store.Settings.EnginePriority);
        Assert.Equal(["tesseract"], store.Settings.EngineOwnCopies.Keys);
        Assert.Equal(["tesseract"], store.Settings.NotifiedEngineVersions.Keys);
        Assert.Equal(AppSettings.CurrentSchemaVersion, store.Settings.SchemaVersion);
    }
}
