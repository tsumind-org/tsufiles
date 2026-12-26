using System.Text.Json;
using System.Text.Json.Nodes;
using TsuFiles.Core.Formats;
using TsuFiles.Core.Presets;
using TsuFiles.Core.Profiles;
using TsuFiles.Core.Settings;

namespace TsuFiles.Core.Tests;

public partial class UserDataStoreTests
{
    [Fact]
    public void Saved_files_are_readable_by_the_owner_only()
    {
        if (OperatingSystem.IsWindows())
            return;
        using var dir = new TempDir();
        var folder = Path.Combine(dir.Path, "TsuFiles");
        var path = Path.Combine(folder, "settings.json");
        var store = new UserDataStore(folder);
        store.Load();
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(folder));
        // Tệp của bản cũ (644) về 600 ở lần lưu kế tiếp.
        File.WriteAllText(path, "{}");
        File.SetUnixFileMode(path, File.GetUnixFileMode(path) | UnixFileMode.GroupRead | UnixFileMode.OtherRead);
        store.SaveSettings();
        store.SaveHistory(notify: false);
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(path));
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(Path.Combine(folder, "history.json")));
    }

    [Fact]
    public void Dragged_links_stay_offline_until_the_user_turns_downloads_on_and_the_choice_is_kept()
    {
        using var dir = new TempDir();
        var path = Path.Combine(dir.Path, "settings.json");
        // Settings saved before the option, with the former "allowLocalNetwork" turned on: downloads stay off (ADR-0009 E5).
        File.WriteAllText(path, """{"schemaVersion":68,"browserDrops":{"folder":"","saveOnlyConverted":true,"allowLocalNetwork":true}}""");
        var store = new UserDataStore(dir.Path);
        store.Load();
        Assert.True(store.Settings.BrowserDrops.SaveOnlyConverted);
        Assert.False(store.Settings.BrowserDrops.DownloadLinks);
        Assert.False(new AppSettings().BrowserDrops.DownloadLinks);

        store.Settings.BrowserDrops.DownloadLinks = true;
        store.SaveSettings();
        var again = new UserDataStore(dir.Path);
        again.Load();
        Assert.True(again.Settings.BrowserDrops.DownloadLinks);
        Assert.True(again.Settings.BrowserDrops.SaveOnlyConverted);
    }

    [Theory]
    [InlineData("{not json", true)]
    [InlineData("null", false)]
    public void A_settings_file_that_cannot_be_read_keeps_every_field_on(string json, bool broken)
    {
        using var dir = new TempDir();
        var path = Path.Combine(dir.Path, "settings.json");
        File.WriteAllText(path, json);
        var store = new UserDataStore(dir.Path);
        store.Load();
        Assert.Empty(store.Settings.TurnedOffFields);
        if (broken) Assert.True(File.Exists(path + ".broken"));
    }

    [Fact]
    public void Turned_off_fields_written_as_null_read_as_every_field_on()
    {
        using var dir = new TempDir();
        var path = Path.Combine(dir.Path, "settings.json");
        File.WriteAllText(path, """{"schemaVersion":58,"turnedOffFields":null}""");
        var store = new UserDataStore(dir.Path);
        store.Load();
        Assert.NotNull(store.Settings.TurnedOffFields);
        Assert.Empty(store.Settings.TurnedOffFields);
        Assert.False(File.Exists(path + ".broken"));
    }

    private static string[] StoredImageSlots(string directory) =>
        JsonNode.Parse(File.ReadAllText(Path.Combine(directory, "profiles.json")))!.AsArray()
            .Single(p => p!["id"]!.GetValue<string>() == "images")!["presetIds"]!.AsArray()
            .Select(p => p!.GetValue<string>()).ToArray();

    [Fact]
    public void Dock_and_menu_bar_preferences_round_trip_independently()
    {
        using var dir = new TempDir();
        var store = new UserDataStore(dir.Path);
        store.Load();
        Assert.True(store.Settings.ShowInDock);
        Assert.True(store.Settings.ShowMenuBarIcon);

        store.Settings.ShowInDock = false;
        store.SaveSettings();
        var dockOff = new UserDataStore(dir.Path);
        dockOff.Load();
        Assert.False(dockOff.Settings.ShowInDock);
        Assert.True(dockOff.Settings.ShowMenuBarIcon);

        dockOff.Settings.ShowInDock = true;
        dockOff.Settings.ShowMenuBarIcon = false;
        dockOff.SaveSettings();
        var menuBarOff = new UserDataStore(dir.Path);
        menuBarOff.Load();
        Assert.True(menuBarOff.Settings.ShowInDock);
        Assert.False(menuBarOff.Settings.ShowMenuBarIcon);

        menuBarOff.Settings.ShowInDock = false;
        menuBarOff.SaveSettings();
        var bothOff = new UserDataStore(dir.Path);
        bothOff.Load();
        Assert.False(bothOff.Settings.ShowInDock);
        Assert.False(bothOff.Settings.ShowMenuBarIcon);
    }

    [Fact]
    public void Version_20_settings_upgrade_preserves_other_values_and_icon_defaults()
    {
        using var dir = new TempDir();
        var path = Path.Combine(dir.Path, "settings.json");
        File.WriteAllText(path, """{ "schemaVersion": 20, "language": "en" }""");

        var store = new UserDataStore(dir.Path);
        store.Load();

        Assert.Equal(AppSettings.CurrentSchemaVersion, store.Settings.SchemaVersion);
        Assert.Equal("vi", store.Settings.Language); // ADR-0021: lựa chọn "en" đã lưu mở bằng tiếng Việt
        Assert.True(store.Settings.ShowInDock);
        Assert.True(store.Settings.ShowMenuBarIcon);
        var rewritten = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        Assert.Equal(AppSettings.CurrentSchemaVersion, (int?)rewritten["schemaVersion"]);
        Assert.True((bool?)rewritten["showInDock"]);
        Assert.True((bool?)rewritten["showMenuBarIcon"]);
        Assert.Equal("vi", (string?)rewritten["language"]);

        var reloaded = new UserDataStore(dir.Path);
        reloaded.Load();
        Assert.Equal(AppSettings.CurrentSchemaVersion, reloaded.Settings.SchemaVersion);
        Assert.Equal("vi", reloaded.Settings.Language); // ADR-0021: lựa chọn "en" đã lưu mở bằng tiếng Việt
        Assert.True(reloaded.Settings.ShowInDock);
        Assert.True(reloaded.Settings.ShowMenuBarIcon);
    }

    [Fact]
    public void Older_TsuFiles_round_trip_restores_missing_icon_defaults()
    {
        using var dir = new TempDir();
        var store = new UserDataStore(dir.Path);
        store.Load();
        store.Settings.Language = "en";
        store.Settings.ShowInDock = false;
        store.Settings.ShowMenuBarIcon = false;
        store.SaveSettings();

        var path = Path.Combine(dir.Path, "settings.json");
        var json = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        json["schemaVersion"] = 20;
        Assert.True(json.Remove("showInDock"));
        Assert.True(json.Remove("showMenuBarIcon"));
        File.WriteAllText(path, json.ToJsonString());

        var migrated = new UserDataStore(dir.Path);
        migrated.Load();

        Assert.Equal(AppSettings.CurrentSchemaVersion, migrated.Settings.SchemaVersion);
        Assert.True(migrated.Settings.ShowInDock);
        Assert.True(migrated.Settings.ShowMenuBarIcon);
        Assert.Equal("vi", migrated.Settings.Language); // ADR-0021: lựa chọn "en" đã lưu mở bằng tiếng Việt
        Assert.False(File.Exists(path + ".broken"));

        var rewritten = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        Assert.Equal(AppSettings.CurrentSchemaVersion, (int?)rewritten["schemaVersion"]);
        Assert.True((bool?)rewritten["showInDock"]);
        Assert.True((bool?)rewritten["showMenuBarIcon"]);
        Assert.Equal("vi", (string?)rewritten["language"]);

        var reloaded = new UserDataStore(dir.Path);
        reloaded.Load();
        Assert.Equal(AppSettings.CurrentSchemaVersion, reloaded.Settings.SchemaVersion);
        Assert.Equal("vi", reloaded.Settings.Language);
        Assert.True(reloaded.Settings.ShowInDock);
        Assert.True(reloaded.Settings.ShowMenuBarIcon);
    }

    [Theory]
    [InlineData("showInDock", "null")]
    [InlineData("showInDock", "\"future\"")]
    [InlineData("showInDock", "42")]
    [InlineData("showMenuBarIcon", "null")]
    [InlineData("showMenuBarIcon", "\"future\"")]
    [InlineData("showMenuBarIcon", "42")]
    public void Unexpected_icon_preference_values_default_on_without_losing_settings(string field, string value)
    {
        using var dir = new TempDir();
        var store = new UserDataStore(dir.Path);
        store.Load();
        store.Settings.Language = "en";
        store.Settings.ShowInDock = field == "showInDock";
        store.Settings.ShowMenuBarIcon = field == "showMenuBarIcon";
        store.SaveSettings();

        var path = Path.Combine(dir.Path, "settings.json");
        var json = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        json[field] = System.Text.Json.Nodes.JsonNode.Parse(value);
        File.WriteAllText(path, json.ToJsonString());

        var reloaded = new UserDataStore(dir.Path);
        reloaded.Load();

        Assert.Equal("vi", reloaded.Settings.Language);
        Assert.True(field == "showInDock" ? reloaded.Settings.ShowInDock : reloaded.Settings.ShowMenuBarIcon);
        Assert.False(field == "showInDock" ? reloaded.Settings.ShowMenuBarIcon : reloaded.Settings.ShowInDock);
        Assert.False(File.Exists(path + ".broken"));
    }

    [Fact]
    public void History_is_kept_until_turned_off_and_can_be_cleared()
    {
        using var dir = new TempDir();
        var store = new UserDataStore(dir.Path);
        store.Load();

        store.AddHistory(new TsuFiles.Core.History.HistoryEntry { JobId = "a" });
        Assert.Single(store.History);

        store.Settings.KeepHistory = false;
        store.AddHistory(new TsuFiles.Core.History.HistoryEntry { JobId = "b" });
        Assert.Single(store.History); // not recorded

        store.ClearHistory();
        var reloaded = new UserDataStore(dir.Path);
        reloaded.Load();
        Assert.Empty(reloaded.History);
    }

    [Fact]
    public void History_keeps_the_newest_entries_up_to_the_limit()
    {
        using var dir = new TempDir();
        var store = new UserDataStore(dir.Path);
        store.Load();
        Assert.Equal(200, store.Settings.HistoryLimit);

        store.Settings.HistoryLimit = 60;
        for (var i = 0; i < 70; i++)
            store.AddHistory(new TsuFiles.Core.History.HistoryEntry { JobId = $"{i}" });
        Assert.Equal(60, store.History.Count);
        Assert.Equal("69", store.History[0].JobId);
        Assert.Equal("10", store.History[^1].JobId);

        // Lowered below the smallest limit: the oldest go with the next conversion, down to that smallest limit.
        store.Settings.HistoryLimit = 0;
        store.SaveSettings();
        store.AddHistory(new TsuFiles.Core.History.HistoryEntry { JobId = "70" });
        Assert.Equal(AppSettings.MinHistoryLimit, store.History.Count);

        var reloaded = new UserDataStore(dir.Path);
        reloaded.Load();
        Assert.Equal(0, reloaded.Settings.HistoryLimit);
        Assert.Equal(AppSettings.MinHistoryLimit, reloaded.Settings.EffectiveHistoryLimit);
        Assert.Equal(AppSettings.MinHistoryLimit, reloaded.History.Count);
    }

    [Fact]
    public void Version_1_settings_are_upgraded_to_the_current_engine_list()
    {
        using var dir = new TempDir();
        File.WriteAllText(Path.Combine(dir.Path, "settings.json"),
            """{ "schemaVersion": 1, "enginePriority": ["magick", "word", "hancom", "libreoffice"] }""");

        var store = new UserDataStore(dir.Path);
        store.Load();

        Assert.Equal(["magick", "markdown", "spreadsheet", "ooxml", "docx-writer", "pdf-text", "pdf-slides", "email", "data", "vector", "cad", "geo", "archive", "ebook", "subtitle", "wic", "ffmpeg", "libreoffice"], store.Settings.EnginePriority);
        Assert.Equal(AppSettings.CurrentSchemaVersion, store.Settings.SchemaVersion);
    }

    [Fact]
    public void Version_13_settings_get_the_data_engine_after_email()
    {
        using var dir = new TempDir();
        File.WriteAllText(Path.Combine(dir.Path, "settings.json"),
            """{ "schemaVersion": 13, "enginePriority": ["magick", "email", "vector", "pandoc", "libreoffice"] }""");

        var store = new UserDataStore(dir.Path);
        store.Load();

        // ... and, from schema 15, the 3D model engine before Pandoc (no CAD or archive engine in this list), from
        // schema 18 the PDF slides engine there too (no PDF text engine), from schema 21 the WIC engine (no FFmpeg),
        // from schema 25 the geospatial engine after the 3D models engine. Schema 77 removes Pandoc, schema 83 the 3D
        // models engine.
        Assert.Equal(["magick", "email", "data", "vector", "geo", "pdf-slides", "wic", "libreoffice"], store.Settings.EnginePriority);
    }

    [Fact]
    public void Version_24_settings_get_the_geo_engine_after_the_3d_models_engine()
    {
        using var dir = new TempDir();
        File.WriteAllText(Path.Combine(dir.Path, "settings.json"),
            """{ "schemaVersion": 24, "enginePriority": ["magick", "cad", "model3d", "archive", "pandoc", "libreoffice"] }""");

        var store = new UserDataStore(dir.Path);
        store.Load();

        Assert.Equal(["magick", "cad", "geo", "archive", "libreoffice"], store.Settings.EnginePriority); // 3D gone in schema 83
        Assert.Equal(AppSettings.CurrentSchemaVersion, store.Settings.SchemaVersion);
    }

    /// <summary>Presets and donuts as a TsuFiles before PDF → PPTX wrote them (schema 17).</summary>
    private static (List<Preset> Presets, List<ToolbarProfile> Profiles) Version17Library()
    {
        var presets = BuiltInData.CreatePresets();
        presets.RemoveAll(p => p.Id == "pdf-slides");
        var profiles = BuiltInData.ProfilesSchema58();
        profiles.Single(p => p.Id == "pdf").PresetIds = [.. BuiltInData.PdfDonutBefore18];
        return (presets, profiles);
    }

    [Fact]
    public void Version_17_settings_get_the_pdf_slides_engine_after_pdf_text()
    {
        using var dir = new TempDir();
        File.WriteAllText(Path.Combine(dir.Path, "settings.json"),
            """{ "schemaVersion": 17, "enginePriority": ["magick", "pdfium", "docx-writer", "pdf-text", "email", "pandoc", "libreoffice"] }""");

        var store = new UserDataStore(dir.Path);
        store.Load();

        Assert.Equal(["magick", "pdfium", "docx-writer", "pdf-text", "pdf-slides", "email", "geo", "wic", "libreoffice"], store.Settings.EnginePriority);
        Assert.Equal(AppSettings.CurrentSchemaVersion, store.Settings.SchemaVersion);
    }

    [Fact]
    public void Version_20_settings_get_the_wic_engine_after_the_other_built_in_engines()
    {
        using var dir = new TempDir();
        File.WriteAllText(Path.Combine(dir.Path, "settings.json"),
            """{ "schemaVersion": 20, "enginePriority": ["magick", "pdfium", "hwpx-writer", "subtitle", "ffmpeg", "pandoc", "libreoffice"] }""");

        var store = new UserDataStore(dir.Path);
        store.Load();

        // Not near the top: the HWPX writer stays among the ranks that win ties (see EbookTests).
        Assert.Equal(["magick", "pdfium", "subtitle", "wic", "ffmpeg", "geo", "libreoffice"], store.Settings.EnginePriority);
        Assert.Equal(AppSettings.CurrentSchemaVersion, store.Settings.SchemaVersion);
    }

    [Fact]
    public void Version_76_settings_lose_the_removed_engines_their_own_copies_and_notices()
    {
        using var dir = new TempDir();
        File.WriteAllText(Path.Combine(dir.Path, "settings.json"),
            """
            { "schemaVersion": 76,
              "enginePriority": ["magick", "rhwp", "unhwp", "markdown", "wic", "ffmpeg", "pandoc", "Calibre", "libreoffice"],
              "engineOwnCopies": { "pandoc": "/opt/pandoc", "ffmpeg": "/opt/ffmpeg" },
              "notifiedEngineVersions": { "calibre": "9.17", "ffmpeg": "8.0" } }
            """);

        var store = new UserDataStore(dir.Path);
        store.Load();

        Assert.Equal(["magick", "rhwp", "markdown", "wic", "ffmpeg", "libreoffice"], store.Settings.EnginePriority);
        Assert.Equal(["ffmpeg"], store.Settings.EngineOwnCopies.Keys);
        Assert.Equal(["ffmpeg"], store.Settings.NotifiedEngineVersions.Keys);
        Assert.Equal(AppSettings.CurrentSchemaVersion, store.Settings.SchemaVersion);
    }

    [Fact]
    public void The_close_action_is_saved_and_one_from_a_newer_TsuFiles_reads_as_ask()
    {
        using var dir = new TempDir();
        var store = new UserDataStore(dir.Path);
        store.Load();
        Assert.Equal(CloseAction.Tray, store.Settings.CloseAction); // TsuFiles: the tray by default
        store.Settings.CloseAction = CloseAction.Quit;
        store.SaveSettings();

        var reloaded = new UserDataStore(dir.Path);
        reloaded.Load();
        Assert.Equal(CloseAction.Quit, reloaded.Settings.CloseAction);

        var path = Path.Combine(dir.Path, "settings.json");
        var json = File.ReadAllText(path);
        Assert.Contains("\"closeAction\": \"Quit\"", json);
        File.WriteAllText(path, json.Replace("\"closeAction\": \"Quit\"", "\"closeAction\": \"Minimize\""));
        var newer = new UserDataStore(dir.Path);
        newer.Load();
        Assert.Equal(CloseAction.Ask, newer.Settings.CloseAction);
        Assert.False(File.Exists(path + ".broken"));
    }

    [Fact]
    public void Enums_are_stored_as_strings()
    {
        using var dir = new TempDir();
        var store = new UserDataStore(dir.Path);
        store.Load();
        store.SaveSettings();

        var json = File.ReadAllText(Path.Combine(dir.Path, "settings.json"));
        Assert.Contains("\"Drag\"", json);
    }

    [Fact]
    public void Corrupt_file_falls_back_to_defaults_and_is_kept()
    {
        using var dir = new TempDir();
        File.WriteAllText(Path.Combine(dir.Path, "presets.json"), "{ not json");
        File.WriteAllText(Path.Combine(dir.Path, "settings.json"), "{ not json");

        var store = new UserDataStore(dir.Path);
        store.Load();

        Assert.NotEmpty(store.Presets);
        Assert.True(store.Settings.ShowInDock);
        Assert.True(store.Settings.ShowMenuBarIcon);
        Assert.True(File.Exists(Path.Combine(dir.Path, "presets.json.broken")));
        Assert.True(File.Exists(Path.Combine(dir.Path, "settings.json.broken")));
    }

    /// <summary>ADR-0021 (phiếu HD-0018): every saved language, whatever the schema, opens in Vietnamese.</summary>
    [Theory]
    [InlineData("ko", 75)]
    [InlineData("zh-CN", 75)]
    [InlineData("pt-BR", 75)]
    [InlineData("vi", 75)]
    [InlineData("en", 75)]
    [InlineData("auto", 75)]
    [InlineData("en", AppSettings.CurrentSchemaVersion)]
    [InlineData("auto", AppSettings.CurrentSchemaVersion)]
    public void Every_saved_language_becomes_vietnamese(string saved, int schema)
    {
        var settings = new AppSettings { SchemaVersion = schema, Language = saved };
        SettingsMigrations.Apply(settings);
        Assert.Equal("vi", settings.Language);
        Assert.Equal(AppSettings.CurrentSchemaVersion, settings.SchemaVersion);
    }
}
