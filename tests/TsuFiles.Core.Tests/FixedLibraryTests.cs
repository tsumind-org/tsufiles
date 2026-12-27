using System.Text.Json.Nodes;
using TsuFiles.Core.Conversion;
using TsuFiles.Core.Formats;
using TsuFiles.Core.History;
using TsuFiles.Core.Presets;
using TsuFiles.Core.Profiles;
using TsuFiles.Core.Settings;

namespace TsuFiles.Core.Tests;

/// <summary>ADR-0014: TsuFiles converts Word, Excel, PDF and pictures into Word, Excel and PDF, with a library nobody edits.</summary>
public class FixedLibraryTests
{
    /// <summary>What a preset of an earlier version may hold, never a real one.</summary>
    private const string Typed = "van-ban-thu";

    private static JsonObject OldPreset(string id, params (string Key, JsonNode Value)[] pdf)
    {
        var options = new JsonObject();
        foreach (var (key, value) in pdf)
            options[key] = value;
        return new JsonObject { ["id"] = id, ["targetFormat"] = "pdf", ["pdf"] = options };
    }

    [Fact]
    public void Every_conversion_makes_word_excel_or_pdf()
    {
        var presets = BuiltInData.CreatePresets();

        Assert.Equal(["to-pdf", "to-docx", "to-xlsx", "merge-pdf", "searchable-pdf"], presets.Select(p => p.Id));
        Assert.All(presets, p => Assert.Contains(p.TargetFormat, (string[])["docx", "xlsx", "pdf"]));
        Assert.All(presets, p => Assert.False(p.IsGroup || p.IsTool));
    }

    [Theory]
    [InlineData("pdf", "scan.pdf")]
    [InlineData("office", "congvan.docx", "cu.doc")]
    [InlineData("spreadsheets", "bang.xlsx", "cu.xls")]
    [InlineData("images", "anh.jpg", "quet.tiff", "dienthoai.heic", "manhinh.png")]
    [InlineData("mixed", "anh.jpg", "congvan.docx")]
    public void Each_kind_of_file_has_its_donut(string expected, params string[] files) =>
        Assert.Equal(expected, ProfileSelector.Select(BuiltInData.CreateProfiles(), files)?.Id);

    [Fact]
    public void A_donut_shows_at_most_five_slices_and_no_back_face()
    {
        Assert.All(BuiltInData.CreateProfiles(), p =>
        {
            Assert.InRange(p.PresetIds.Count, 2, 5);
            Assert.True(p.BackPresetIds is null or { Count: 0 });
        });
    }

    [Fact]
    public void The_library_files_of_an_older_version_are_neither_read_nor_changed()
    {
        using var dir = new TempDir();
        var presets = dir.File("presets.json", """[{ "id": "mine", "name": "Của tôi", "targetFormat": "mp4" }]""");
        var profiles = dir.File("profiles.json", "[]");
        dir.File("settings.json", """{ "schemaVersion": 90 }""");

        var store = new UserDataStore(dir.Path);
        store.Load();
        store.SaveSettings();

        Assert.Equal(5, store.Presets.Count);
        Assert.Equal(5, store.Profiles.Count);
        Assert.Null(store.FindPreset("mine"));
        Assert.Contains("\"mine\"", File.ReadAllText(presets));
        Assert.Equal("[]", File.ReadAllText(profiles));
    }

    [Fact]
    public void A_plain_text_pdf_password_of_an_old_preset_does_not_stay_on_disk()
    {
        using var dir = new TempDir();
        var presets = dir.File("presets.json", new JsonArray(
            OldPreset("khoa", ("password", Typed), ("splitPages", true)), OldPreset("ma-hoa", ("protectedPassword", "dpapi:v1:gia"))).ToJsonString());
        dir.File("settings.json", """{ "schemaVersion": 89 }""");

        new UserDataStore(dir.Path).Load();

        var after = JsonNode.Parse(File.ReadAllText(presets))!.AsArray();
        Assert.DoesNotContain(Typed, File.ReadAllText(presets));
        Assert.True(after[0]!["pdf"]!["passwordLeftOut"]!.GetValue<bool>());
        Assert.True(after[0]!["pdf"]!["splitPages"]!.GetValue<bool>());
        Assert.Equal("dpapi:v1:gia", after[1]!["pdf"]!["protectedPassword"]!.GetValue<string>());
        Assert.Equal([presets, Path.Combine(dir.Path, "settings.json")], Directory.GetFiles(dir.Path).Order());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("{ not json")]
    public void It_goes_too_when_the_settings_are_missing_or_broken(string? settings)
    {
        using var dir = new TempDir();
        var presets = dir.File("presets.json", "\uFEFF" + new JsonArray(OldPreset("khoa", ("password", Typed))).ToJsonString());
        if (settings is not null)
            dir.File("settings.json", settings);

        new UserDataStore(dir.Path).Load();

        Assert.DoesNotContain(Typed, File.ReadAllText(presets));
    }

    [Fact]
    public void Version_90_settings_lose_the_choices_no_page_shows_and_keep_the_rest()
    {
        using var dir = new TempDir();
        dir.File("settings.json",
            """
            { "schemaVersion": 90,
              "startWithSystem": false,
              "theme": { "style": "MaterialYou", "mode": "Dark", "accent": "#112233", "cornerRadius": 2 },
              "donut": { "opacity": 0.2, "outerRadius": 200 },
              "turnedOffFields": ["cad", "legacy"],
              "zipGeoResults": true,
              "collectDroppedFiles": true,
              "historyLimit": 1500,
              "browserDrops": { "folder": "D:/tai", "saveOnlyConverted": true, "downloadLinks": true },
              "keepFileDates": true,
              "excludedProcesses": ["acad"],
              "defaultOutput": { "location": "Subfolder", "subfolderName": "ket-qua" } }
            """);

        var store = new UserDataStore(dir.Path);
        store.Load();

        var settings = store.Settings;
        Assert.Equal(ThemeStyle.NightOwl, settings.Theme.Style);
        Assert.Equal(ThemeMode.Dark, settings.Theme.Mode);
        Assert.Equal(new ThemeSettings().Accent, settings.Theme.Accent);
        Assert.Equal(new DonutSettings().Opacity, settings.Donut.Opacity);
        Assert.Empty(settings.TurnedOffFields);
        Assert.False(settings.ZipGeoResults);
        Assert.False(settings.CollectDroppedFiles);
        Assert.Equal(1500, settings.HistoryLimit); // lower would delete history
        Assert.Equal(("", false), (settings.BrowserDrops.Folder, settings.BrowserDrops.SaveOnlyConverted));
        // What the Settings page or nothing at all replaces stays as the user had it.
        Assert.False(settings.StartWithSystem);
        Assert.True(settings.KeepFileDates);
        Assert.Equal(["acad"], settings.ExcludedProcesses);
        Assert.Equal("ket-qua", settings.DefaultOutput.SubfolderName);
    }

    [Fact]
    public void A_watch_folder_of_a_removed_preset_is_switched_off_and_the_others_go_on()
    {
        using var dir = new TempDir();
        dir.File("settings.json",
            """
            { "schemaVersion": 90,
              "watchFolders": [
                { "id": "a", "enabled": true, "folder": "/quet", "presetId": "to-pdf" },
                { "id": "b", "enabled": true, "folder": "/phim", "presetId": "to-mp4", "include": ["*.mov"] } ] }
            """);

        var store = new UserDataStore(dir.Path);
        store.Load();

        var (kept, stopped) = (store.Settings.WatchFolders[0], store.Settings.WatchFolders[1]);
        Assert.True(kept.Enabled);
        Assert.Equal("to-pdf", kept.PresetId);
        Assert.False(stopped.Enabled);
        Assert.Equal("", stopped.PresetId);
        Assert.Equal("/phim", stopped.Folder);
        Assert.Equal(["*.mov"], stopped.Include);
    }

    [Fact]
    public void Upgrading_keeps_every_history_entry()
    {
        using var dir = new TempDir();
        dir.File("settings.json", """{ "schemaVersion": 90, "historyLimit": 300 }""");
        dir.File("history.json", "[" + string.Join(",", Enumerable.Range(0, 300).Select(i => $$"""{ "jobId": "cu-{{i}}" }""")) + "]");
        var store = new UserDataStore(dir.Path);
        store.Load();

        store.AddHistory(new HistoryEntry { JobId = "moi" });

        Assert.Equal(300, store.History.Count);
        Assert.Equal("cu-298", store.History[^1].JobId);
    }

    [Theory]
    [InlineData("password", Typed)]
    [InlineData("protectedPassword", "dpapi:v1:gia")]
    [InlineData("passwordLeftOut", true)]
    public void A_watch_folder_that_locked_its_pdfs_does_not_go_on_writing_open_ones(string key, object value)
    {
        using var dir = new TempDir();
        // Edited by hand: a comment and a trailing comma.
        dir.File("presets.json", $"[ {OldPreset("to-pdf", (key, JsonValue.Create(value)!)).ToJsonString()}, {OldPreset("to-docx").ToJsonString()}, /* sửa tay */ ]");
        dir.File("settings.json",
            """
            { "schemaVersion": 90,
              "watchFolders": [ { "id": "a", "folder": "/mat", "presetId": "to-pdf" }, { "id": "b", "folder": "/thuong", "presetId": "to-docx" } ] }
            """);

        var store = new UserDataStore(dir.Path);
        store.Load();

        Assert.False(store.Settings.WatchFolders[0].Enabled);
        Assert.Equal("", store.Settings.WatchFolders[0].PresetId);
        Assert.True(store.Settings.WatchFolders[1].Enabled);
        Assert.DoesNotContain(Typed, File.ReadAllText(Path.Combine(dir.Path, "presets.json")));

        // Chosen again, it stays on at the next start.
        store.Settings.WatchFolders[0].PresetId = "to-pdf";
        store.Settings.WatchFolders[0].Enabled = true;
        store.SaveSettings();
        var again = new UserDataStore(dir.Path);
        again.Load();
        Assert.True(again.Settings.WatchFolders[0].Enabled);
    }

    [Fact]
    public void Old_presets_that_cannot_be_read_stop_only_the_folders_that_write_pdfs()
    {
        using var dir = new TempDir();
        dir.File("presets.json", "[ { hỏng");
        dir.File("settings.json",
            """
            { "schemaVersion": 90,
              "watchFolders": [ { "id": "a", "folder": "/a", "presetId": "merge-pdf" }, { "id": "b", "folder": "/b", "presetId": "to-docx" } ] }
            """);

        var store = new UserDataStore(dir.Path);
        store.Load();

        Assert.Equal([false, true], store.Settings.WatchFolders.Select(r => r.Enabled));
        Assert.Equal("[ { hỏng", File.ReadAllText(Path.Combine(dir.Path, "presets.json")));
    }

    [Fact]
    public void The_step_runs_once_so_later_choices_stay()
    {
        using var dir = new TempDir();
        dir.File("settings.json", """{ "schemaVersion": 90 }""");
        var store = new UserDataStore(dir.Path);
        store.Load();
        store.Settings.WatchFolders.Add(new() { Id = "c", Folder = "/moi", PresetId = "to-docx" });
        store.Settings.Theme.Mode = ThemeMode.Light;
        store.SaveSettings();
        store.AddHistory(new HistoryEntry { JobId = "job-1", PresetName = "Word" });

        var again = new UserDataStore(dir.Path);
        again.Load();

        Assert.True(Assert.Single(again.Settings.WatchFolders).Enabled);
        Assert.Equal(ThemeMode.Light, again.Settings.Theme.Mode);
        Assert.Equal("job-1", Assert.Single(again.History).JobId);
    }

    [Theory]
    [InlineData("jpg", "to-docx", true)]
    [InlineData("heic", "to-docx", true)]
    [InlineData("jpg", "to-pdf", false)]
    [InlineData("jpg", "searchable-pdf", true)]
    [InlineData("pdf", "to-docx", false)] // looked into first: only its scanned pages are recognized
    [InlineData("pdf", "searchable-pdf", true)]
    [InlineData("docx", "to-pdf", false)]
    public void A_picture_going_to_word_is_recognized(string from, string preset, bool expected) =>
        Assert.Equal(expected, BuiltInData.CreatePresets().Single(p => p.Id == preset).RecognizesTextOf(from));

    [Fact]
    public async Task The_engine_after_the_recognition_is_told_to_read_the_recognized_text()
    {
        using var dir = new TempDir();
        var photo = dir.File("cong-van.jpg", "x");
        var preset = BuiltInData.CreatePresets().Single(p => p.Id == "to-docx");
        var ocr = new RecordingConverter("tesseract", new ConversionEdge("jpg", "pdf", Ocr: true));
        var word = new RecordingConverter("docx-writer", new ConversionEdge("pdf", "docx"));
        await using var queue = new JobQueue(new ConverterCatalog([ocr, word]));
        var job = new ConversionJob([photo], preset, "Word");

        await queue.RunAsync(job);

        Assert.Equal(FileState.Done, Assert.Single(job.Files).State);
        Assert.Equal([true], ocr.OcrSeen);
        Assert.Equal([true], word.OcrSeen);
        Assert.False(preset.Pdf.Ocr); // the library's own preset is shared: a job changes a copy
    }

    [Fact]
    public async Task A_picture_goes_to_word_only_with_an_ocr_engine()
    {
        using var dir = new TempDir();
        var preset = BuiltInData.CreatePresets().Single(p => p.Id == "to-docx");
        await using var queue = new JobQueue(new ConverterCatalog([
            new RecordingConverter("pdfsharp", new ConversionEdge("jpg", "pdf")), new RecordingConverter("docx-writer", new ConversionEdge("pdf", "docx"))]));
        var job = new ConversionJob([dir.File("anh.jpg", "x")], preset, "Word");

        await queue.RunAsync(job);

        var file = Assert.Single(job.Files);
        Assert.Equal(FileState.Failed, file.State);
        Assert.Equal("error.no_route", file.ErrorKey);
        Assert.True(file.FailedRoute!.Ocr); // the app names Tesseract from it
    }

    private sealed class RecordingConverter(string id, params ConversionEdge[] edges) : IConverter
    {
        public List<bool> OcrSeen { get; } = [];
        public string Id => id;
        public string DisplayName => id;
        public IReadOnlyList<ConversionEdge> Edges => edges;
        public int MaxParallelism => 0;
        public EngineStatus GetStatus() => EngineStatus.Available(id);

        public Task<IReadOnlyList<string>> ConvertAsync(ConversionStep step, IProgress<double>? progress, CancellationToken cancellationToken)
        {
            OcrSeen.Add(step.Preset.Pdf.Ocr);
            var output = step.Output.Allocate(step.To)!;
            File.WriteAllText(output, step.To);
            return Task.FromResult<IReadOnlyList<string>>([output]);
        }
    }
}
