// Loads and saves settings.json and history.json. The conversions and donuts are built in (ADR-0014): the presets.json and
// profiles.json of TsuFiles up to 26.12.2602 stay on disk and are not read; only a PDF password in plain text is taken out of them
// (ForgetPlainPasswords).
// Writes are atomic (temp file + replace) so a crash never leaves a half-written file.

using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using TsuFiles.Core.Formats;
using TsuFiles.Core.History;
using TsuFiles.Core.Platform;
using TsuFiles.Core.Presets;
using TsuFiles.Core.Profiles;

namespace TsuFiles.Core.Settings;

/// <summary>
/// In-memory copy of all user data plus persistence. The app keeps exactly one instance.
/// </summary>
public sealed class UserDataStore
{
    private readonly ILogger _log;
    private readonly object _saveLock = new();

    public UserDataStore(string directory, ILogger<UserDataStore>? log = null)
    {
        Directory = directory;
        _log = log ?? (ILogger)NullLogger.Instance;
    }

    /// <summary>
    /// Environment variable that moves all of TsuFiles's per-user data (settings, logs, downloaded engines) to another
    /// folder and gives that copy its own single instance: a development or test copy then never touches, or talks
    /// to, the TsuFiles the user runs. A copy started with it also leaves the system integration alone.
    /// </summary>
    public const string DirectoryVariable = "TSUFILES_DATA_DIR";

    /// <summary>The folder <see cref="DirectoryVariable"/> points to (full path), or null when it is not set.</summary>
    public static string? OverrideDirectory => DirectoryFrom(Environment.GetEnvironmentVariable(DirectoryVariable));

    /// <summary>
    /// Default data directory: %APPDATA%\TsuMIND\TsuFiles on Windows (CN2b; 2.4.1 used %APPDATA%\TsuFiles, which stays
    /// in use until LegacyDataMigration has copied it), ~/Library/Application Support/TsuFiles on macOS, or the folder in
    /// <see cref="DirectoryVariable"/>. TsuFiles 2.4.0-vn.* used "Filee" (see LegacyDataMigration and DataLocations).
    /// </summary>
    public static string DefaultDirectory =>
        OverrideDirectory ?? DataLocations.ResolveUserDataFolder(DataLocations.AppData, DataLocations.UsesPublisherLayout);

    /// <summary>
    /// Log folder: %LOCALAPPDATA%\TsuMIND\TsuFiles\Logs on Windows (CN2b), the "logs" folder in the data directory
    /// elsewhere and with <see cref="DirectoryVariable"/>.
    /// </summary>
    public static string DefaultLogDirectory =>
        OverrideDirectory is { } overridden
            ? Path.Combine(overridden, DataLocations.LegacyLogsFolderName)
            : DataLocations.LogFolder(DataLocations.AppData, DataLocations.LocalAppData, DataLocations.UsesPublisherLayout);

    internal static string? DirectoryFrom(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : Path.TrimEndingDirectorySeparator(Path.GetFullPath(value.Trim()));

    public string Directory { get; }

    public AppSettings Settings { get; private set; } = new();
    public IReadOnlyList<Preset> Presets { get; } = BuiltInData.CreatePresets();
    public IReadOnlyList<ToolbarProfile> Profiles { get; } = BuiltInData.CreateProfiles();
    public List<HistoryEntry> History { get; private set; } = [];

    /// <summary>Raised after settings were saved.</summary>
    public event EventHandler? SettingsChanged;

    /// <summary>Raised after a history entry was added or changed, or the history cleared.</summary>
    public event EventHandler? HistoryChanged;

    private string SettingsPath => Path.Combine(Directory, "settings.json");
    private string HistoryPath => Path.Combine(Directory, "history.json");

    /// <summary>Loads everything from disk, falling back to defaults for missing or corrupt files.</summary>
    public void Load()
    {
        CreateOwnerOnlyDirectory(Directory);
        var saved = Read(SettingsPath, TsuFilesJsonContext.Default.AppSettings);
        Settings = saved ?? new AppSettings();
        Settings.TurnedOffFields ??= [];
        if (saved is null)
        {
            // TsuFiles (ADR-0003): bản cài mới, hoặc settings.json hỏng, mở bằng kiểu Cú đêm, sáng/tối theo hệ điều hành.
            Settings.Theme.Style = ThemeStyle.NightOwl;
            Settings.Theme.Mode = ThemeMode.System;
        }
        History = Read(HistoryPath, TsuFilesJsonContext.Default.ListHistoryEntry) ?? [];

        var schema = Settings.SchemaVersion;
        SettingsMigrations.Apply(Settings);

        // On every start, not only on the upgrade: the file may be in use the first time, or the settings lost.
        var locked = ForgetPlainPasswords(Path.Combine(Directory, "presets.json"));
        // The built-in presets go on under the same ids, without a password someone set in them: a watch folder that locked
        // its PDFs must not go on writing open ones. Unknown (the file can't be read) counts as locked, for PDF targets.
        if (schema < 91)
        {
            foreach (var rule in Settings.WatchFolders.Where(r => r.PresetId.Length > 0 && (locked?.Contains(r.PresetId) ?? FindPreset(r.PresetId)?.TargetFormat == "pdf")))
            {
                rule.PresetId = "";
                rule.Enabled = false;
            }
        }

        // Persist upgrades right away so they run once, even if the user never changes a setting.
        if (schema < AppSettings.CurrentSchemaVersion && File.Exists(SettingsPath))
            Write(SettingsPath, Settings, TsuFilesJsonContext.Default.AppSettings);
    }

    /// <summary>
    /// TsuFiles up to 26.12.1601 kept the PDF password of a preset as plain text, and later ones encrypted it the first
    /// time they read the file. Nothing reads the file any more (ADR-0014), so the plain text goes now. The preset is
    /// marked as having lost it, as those versions do: one of them started again refuses to write a PDF without it.
    /// </summary>
    /// <returns>The presets that had a password, in any form; null when the file can't be read.</returns>
    private HashSet<string>? ForgetPlainPasswords(string path)
    {
        HashSet<string> locked = [];
        if (!File.Exists(path))
            return locked;
        try
        {
            // Read as those versions read it: comments and trailing commas are fine.
            var options = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
            JsonArray presets;
            using (var stream = File.OpenRead(path)) // a stream, as those versions: it may start with a byte order mark
            {
                if (JsonNode.Parse(stream, documentOptions: options) is not JsonArray array)
                    return locked;
                presets = array;
            }
            var found = false;
            foreach (var preset in presets.OfType<JsonObject>())
            {
                if (preset["pdf"] is not JsonObject pdf)
                    continue;
                static bool Holds(JsonNode? node) => node is JsonValue value && value.TryGetValue<string>(out var text) && text.Length > 0;
                var plain = Holds(pdf["password"]);
                var marked = pdf["passwordLeftOut"] is JsonValue left && left.TryGetValue<bool>(out var gone) && gone;
                if ((plain || marked || Holds(pdf["protectedPassword"])) && preset["id"] is JsonValue id && id.TryGetValue<string>(out var name))
                    locked.Add(name);
                if (!plain)
                    continue;
                pdf.Remove("password");
                pdf["passwordLeftOut"] = true;
                found = true;
            }
            if (!found)
                return locked;
            var temporary = path + ".tmp";
            File.WriteAllText(temporary, presets.ToJsonString());
            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(temporary, OwnerOnlyFile);
            File.Move(temporary, path, overwrite: true);
            _log.LogInformation("Took the plain-text PDF password out of the presets of an earlier version");
            return locked;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            // ArgumentException: a key twice in one object.
            _log.LogWarning(ex, "Could not look for a plain-text PDF password in {Path}", path);
            return null;
        }
    }

    public void SaveSettings()
    {
        Write(SettingsPath, Settings, TsuFilesJsonContext.Default.AppSettings);
        SettingsChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Remembers the window zoom (<see cref="AppSettings.UiScale"/>) without raising <see cref="SettingsChanged"/>:
    /// the zoom is already applied, and nothing else changed that would have to be applied again.
    /// </summary>
    public void SaveUiScale(double scale)
    {
        Settings.UiScale = scale;
        Write(SettingsPath, Settings, TsuFilesJsonContext.Default.AppSettings);
    }

    /// <summary>
    /// Remembers where the main window was (<see cref="AppSettings.MainWindow"/>), quietly as <see cref="SaveUiScale"/>:
    /// nothing else depends on it.
    /// </summary>
    public void SaveMainWindow(WindowBounds bounds)
    {
        Settings.MainWindow = bounds;
        Write(SettingsPath, Settings, TsuFilesJsonContext.Default.AppSettings);
    }

    /// <summary>
    /// Remembers whether the main window's navigation is collapsed (<see cref="AppSettings.NavCollapsed"/>), quietly as
    /// <see cref="SaveUiScale"/>: the window already shows it.
    /// </summary>
    public void SaveNavCollapsed(bool collapsed)
    {
        Settings.NavCollapsed = collapsed;
        Write(SettingsPath, Settings, TsuFilesJsonContext.Default.AppSettings);
    }

    /// <summary>Records a finished conversion, unless the user turned the history off (<see cref="AppSettings.KeepHistory"/>).</summary>
    public void AddHistory(HistoryEntry entry)
    {
        if (!Settings.KeepHistory)
            return;
        // A lowered limit drops the oldest entries here, with the next conversion.
        var limit = Settings.EffectiveHistoryLimit;
        lock (_saveLock)
        {
            History.Insert(0, entry);
            if (History.Count > limit)
                History.RemoveRange(limit, History.Count - limit);
        }
        Write(HistoryPath, History, TsuFilesJsonContext.Default.ListHistoryEntry);
        HistoryChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Saves a change to an entry already in <see cref="History"/> (Undo marks results moved, and the entry undone).
    /// <paramref name="notify"/> false leaves the list as it is shown, so the card can say why it stopped.
    /// </summary>
    public void SaveHistory(bool notify = true)
    {
        Write(HistoryPath, History, TsuFilesJsonContext.Default.ListHistoryEntry);
        if (notify)
            HistoryChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ClearHistory()
    {
        lock (_saveLock)
            History.Clear();
        Write(HistoryPath, History, TsuFilesJsonContext.Default.ListHistoryEntry);
        HistoryChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Does nothing: the library is fixed (ADR-0014). For the unused clip window only; both go next (TG8a, part 4).</summary>
    public void SaveLibrary() { }

    public Preset? FindPreset(string id) => Presets.FirstOrDefault(p => p.Id == id);

    /// <summary>The preset <paramref name="id"/> when it converts (a group or tool doesn't), for every place that runs one.</summary>
    public Preset? FindConversion(string id) => Presets.FirstOrDefault(p => p.Id == id && !p.IsGroup && !p.IsTool);

    private T? Read<T>(string path, JsonTypeInfo<T> type) where T : class
    {
        if (!File.Exists(path))
            return null;
        try
        {
            using var stream = File.OpenRead(path);
            return JsonSerializer.Deserialize(stream, type);
        }
        catch (Exception ex) when (ex is JsonException or IOException or NotSupportedException)
        {
            // Keep the broken file for inspection and continue with defaults.
            _log.LogWarning(ex, "Could not read {Path}; using defaults", path);
            try
            {
                File.Copy(path, path + ".broken", overwrite: true);
            }
            catch (IOException) { }
            return null;
        }
    }

    private const UnixFileMode OwnerOnlyFile = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    private const UnixFileMode OwnerOnlyFolder = OwnerOnlyFile | UnixFileMode.UserExecute;

    /// <summary>Creates a missing folder as owner-only (700); an existing folder's mode is left as it is.</summary>
    private static void CreateOwnerOnlyDirectory(string folder)
    {
        if (OperatingSystem.IsWindows())
            System.IO.Directory.CreateDirectory(folder);
        else
            System.IO.Directory.CreateDirectory(folder, OwnerOnlyFolder);
    }

    private void Write<T>(string path, T value, JsonTypeInfo<T> type)
    {
        lock (_saveLock)
        {
            CreateOwnerOnlyDirectory(Path.GetDirectoryName(path)!);
            var temp = path + ".tmp";
            using (var stream = File.Create(temp))
                JsonSerializer.Serialize(stream, value, type);
            // MH1: các tệp này mang đường dẫn riêng của người dùng (thư mục theo dõi, lịch sử) - chỉ chủ đọc được (600),
            // kể cả tệp cũ 644 (đổi tên đè bằng tệp tạm 600 ở lần lưu kế tiếp). Windows dùng ACL của hồ sơ người dùng.
            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(temp, OwnerOnlyFile);
            File.Move(temp, path, overwrite: true);
        }
    }
}

/// <summary>Upgrades settings written by older versions. Add one step per schema bump.</summary>
internal static class SettingsMigrations
{
    public static void Apply(AppSettings settings)
    {
        // v2: engines "pandoc-hwpx" (HWPX without Hancom Office, placed before "hancom" so HWPX saving needs
        //     no approval dialog) and "pandoc" (Markdown) were added.
        if (settings.SchemaVersion < 2)
        {
            InsertBefore(settings.EnginePriority, "pandoc-hwpx", "hancom");
            InsertBefore(settings.EnginePriority, "pandoc", "libreoffice");
        }

        // v3: the Hancom Office engine was removed (rhwp converts HWP <-> HWPX without the approval dialog of 한글)
        //     and "pandoc-hwpx" became "hwpx-writer" (DOCX is read without Pandoc).
        if (settings.SchemaVersion < 3)
        {
            settings.EnginePriority.Remove("hancom");
            var index = settings.EnginePriority.IndexOf("pandoc-hwpx");
            if (index >= 0)
                settings.EnginePriority[index] = "hwpx-writer";
        }

        // v4: built-in "markdown" engine (Markdig, no Pandoc needed); the "text" toolbar profile is added by
        //     ApplyToLibrary.
        if (settings.SchemaVersion < 4)
            InsertBefore(settings.EnginePriority, "markdown", "hwpx-writer");

        // v5: Microsoft Word automation was removed (TsuFiles no longer uses software installed on the system) and the
        //     built-in "spreadsheet" engine (XLSX <-> CSV) was added; profiles are split by ApplyToLibrary.
        if (settings.SchemaVersion < 5)
        {
            settings.EnginePriority.Remove("word");
            InsertBefore(settings.EnginePriority, "spreadsheet", "hwpx-writer");
        }

        // v6: engines for the rest of the format catalog. Built-in ones go before Pandoc, optional downloads
        //     before LibreOffice (the fallback that stays last).
        if (settings.SchemaVersion < 6)
        {
            InsertBefore(settings.EnginePriority, "ooxml", "hwpx-writer");
            foreach (var id in new[] { "docx-writer", "pdf-text", "email", "vector", "icns", "font", "cad", "archive", "ebook", "ffmpeg" })
                InsertBefore(settings.EnginePriority, id, "pandoc");
            foreach (var id in new[] { "ghostscript", "calibre" })
                InsertBefore(settings.EnginePriority, id, "libreoffice");
        }

        // v12: built-in "subtitle" engine (SRT, ASS, WebVTT, SAMI, LRC, TTML, ...), before FFmpeg.
        if (settings.SchemaVersion < 12)
            InsertBefore(settings.EnginePriority, "subtitle", "ffmpeg");

        // v14: built-in "data" engine (JSON, YAML, TOML, XML, CSV, vCard), next to the e-mail engine.
        if (settings.SchemaVersion < 14 && !settings.EnginePriority.Contains("data"))
        {
            var email = settings.EnginePriority.IndexOf("email");
            if (email >= 0)
                settings.EnginePriority.Insert(email + 1, "data");
            else
                InsertBefore(settings.EnginePriority, "data", "pandoc");
        }

        // v15: built-in "model3d" engine (3D models: GLB, glTF, STL, OBJ, 3MF, PLY), after the CAD engine (else before
        //      the archive engine, else before Pandoc like the other built-in engines).
        if (settings.SchemaVersion < 15 && !settings.EnginePriority.Contains("model3d"))
        {
            var cad = settings.EnginePriority.IndexOf("cad");
            if (cad >= 0)
                settings.EnginePriority.Insert(cad + 1, "model3d");
            else
                InsertBefore(settings.EnginePriority, "model3d", settings.EnginePriority.Contains("archive") ? "archive" : "pandoc");
        }

        // v25: built-in "geo" engine (GeoJSON, KML, KMZ, GPX, Shapefile and CSV points), after the 3D models engine (else
        //      before the archive engine, else before Pandoc).
        if (settings.SchemaVersion < 25 && !settings.EnginePriority.Contains("geo"))
        {
            var models = settings.EnginePriority.IndexOf("model3d");
            if (models >= 0)
                settings.EnginePriority.Insert(models + 1, "geo");
            else
                InsertBefore(settings.EnginePriority, "geo", settings.EnginePriority.Contains("archive") ? "archive" : "pandoc");
        }

        // v18: built-in "pdf-slides" engine (PDF → PPTX, a picture of each page per slide), after "pdf-text".
        if (settings.SchemaVersion < 18 && !settings.EnginePriority.Contains("pdf-slides"))
        {
            var text = settings.EnginePriority.IndexOf("pdf-text");
            if (text >= 0)
                settings.EnginePriority.Insert(text + 1, "pdf-slides");
            else
                InsertBefore(settings.EnginePriority, "pdf-slides", "pandoc");
        }

        // v21: built-in "wic" engine (JPEG XR through the Windows Imaging Component), after the other built-in engines:
        //      no other engine reads JPEG XR, and higher up it would push the HWPX writer out of the ranks that win
        //      ties. (Schema 21 may be renumbered if another change takes it first.)
        if (settings.SchemaVersion < 21)
            InsertBefore(settings.EnginePriority, "wic", settings.EnginePriority.Contains("ffmpeg") ? "ffmpeg" : "pandoc");

        // v75 (TsuFiles): closing the window keeps TsuFiles in the tray by default. Users who never answered the
        //      question ("Ask", the old default) get the new default; a choice made in Settings (Quit) stays.
        if (settings.SchemaVersion < 75 && settings.CloseAction == CloseAction.Ask)
            settings.CloseAction = CloseAction.Tray;

        // v76 (TsuFiles, phiếu TG1): only Vietnamese and English ship. Since ADR-0021 every language becomes Vietnamese at
        //      the end of Apply.

        // v77 (TsuFiles, phiếu TG1 G2): the engines that duplicated another one are gone: Pandoc (the built-in Markdown,
        //      DOCX and HWPX writers), calibre (the built-in e-book engine), Apple Vision (Tesseract) and Unhwp (rhwp).
        //      WIC stays: no other engine reads JPEG XR. Their ids leave the priority list, the user's own copies and the update notices.
        if (settings.SchemaVersion < 77)
        {
            foreach (var id in RemovedEngines)
            {
                settings.EnginePriority.RemoveAll(e => string.Equals(e, id, StringComparison.OrdinalIgnoreCase));
                settings.EngineOwnCopies.Remove(id);
                settings.NotifiedEngineVersions.Remove(id);
            }
        }

        // v80 (TsuFiles, phiếu TG1 G3b): the local AI engines are gone (Whisper, Upscayl, the Ollama translator).
        if (settings.SchemaVersion < 80)
        {
            foreach (var id in RemovedLocalAiEngines)
            {
                settings.EnginePriority.RemoveAll(e => string.Equals(e, id, StringComparison.OrdinalIgnoreCase));
                settings.EngineOwnCopies.Remove(id);
                settings.NotifiedEngineVersions.Remove(id);
            }
        }

        // v81 (TsuFiles, phiếu TG1 G3b): fonts, Ghostscript (EPS / PostScript) and writing ISO images are gone; the
        //      Fonts field went with its format category.
        if (settings.SchemaVersion < 81)
        {
            foreach (var id in RemovedFontGsIsoEngines)
            {
                settings.EnginePriority.RemoveAll(e => string.Equals(e, id, StringComparison.OrdinalIgnoreCase));
                settings.EngineOwnCopies.Remove(id);
                settings.NotifiedEngineVersions.Remove(id);
            }
            settings.TurnedOffFields.RemoveAll(f => string.Equals(f, "font", StringComparison.OrdinalIgnoreCase));
        }

        // v82 (TsuFiles, phiếu TG1 G3a): HWP and HWPX are no formats of TsuFiles; the HWPX writer became part of the
        //      built-in PDF renderer (rhwp), and LibreOffice no longer gets the H2Orestart extension and its Java.
        if (settings.SchemaVersion < 82)
        {
            foreach (var id in RemovedHwpEngines)
            {
                settings.EnginePriority.RemoveAll(e => string.Equals(e, id, StringComparison.OrdinalIgnoreCase));
                settings.EngineOwnCopies.Remove(id);
                settings.NotifiedEngineVersions.Remove(id);
            }
            settings.TurnedOffFields.RemoveAll(f => string.Equals(f, "hwp", StringComparison.OrdinalIgnoreCase));
        }

        // v83 (TsuFiles, phiếu TG3 G3c): 3D models, pictures to 3D relief and macOS icons (ICNS) are gone; the 3D models
        //      field went with its format category.
        if (settings.SchemaVersion < 83)
        {
            foreach (var id in Removed3dIcnsEngines)
            {
                settings.EnginePriority.RemoveAll(e => string.Equals(e, id, StringComparison.OrdinalIgnoreCase));
                settings.EngineOwnCopies.Remove(id);
                settings.NotifiedEngineVersions.Remove(id);
            }
            settings.TurnedOffFields.RemoveAll(f => string.Equals(f, "model3d", StringComparison.OrdinalIgnoreCase));
        }

        // v91 (TsuFiles, ADR-0014): only Word, Excel, PDF and pictures; the pages for fields, themes, the donut's looks
        //      and browser downloads are gone. What could only be changed there goes back to its default, so nobody is left
        //      with a choice no page shows. A watch folder whose preset is gone is switched off until a new target is
        //      picked: converting to something else on its own could surprise.
        if (settings.SchemaVersion < 91)
        {
            settings.TurnedOffFields = [];
            settings.Theme = new ThemeSettings { Style = ThemeStyle.NightOwl, Mode = settings.Theme.Mode };
            settings.Donut = new DonutSettings();
            settings.ZipGeoResults = false;
            settings.CollectDroppedFiles = false;
            settings.BrowserDrops.DownloadLinks = false;
            // Never lower: the next conversion would delete the entries above the limit.
            settings.HistoryLimit = Math.Max(settings.HistoryLimit, new AppSettings().HistoryLimit);
            var known = BuiltInData.CreatePresets().Select(p => p.Id).ToHashSet();
            foreach (var rule in settings.WatchFolders.Where(r => !known.Contains(r.PresetId)))
            {
                rule.PresetId = "";
                rule.Enabled = false;
            }
        }

        if (settings.Triggers.Count == 0)
            settings.Triggers = TriggerGesture.Defaults();

        // TsuFiles (ADR-0021, phiếu HD-0018): chỉ tiếng Việt. Mọi lần nạp, không theo số lược đồ: lựa chọn "en"/"auto" của
        //      bản 2.4.x, hay một settings.json sửa tay, đều mở bằng tiếng Việt - không lỗi, không hỏi lại.
        settings.Language = ForkDefaults.DefaultLanguage;

        settings.SchemaVersion = AppSettings.CurrentSchemaVersion;
    }

    /// <summary>Engine ids removed in schema 77 (phiếu TG1 G2).</summary>
    internal static readonly string[] RemovedEngines = ["pandoc", "calibre", "vision", "unhwp"];

    /// <summary>Engine ids removed in schema 82 (phiếu TG1 G3a): rhwp stays, as the built-in PDF renderer.</summary>
    internal static readonly string[] RemovedHwpEngines = ["hwpx-writer", "h2orestart", "jre"];

    /// <summary>Engine ids removed in schema 83 (phiếu TG3 G3c).</summary>
    internal static readonly string[] Removed3dIcnsEngines = ["model3d", "image3d", "icns"];

    /// <summary>Engine ids removed in schema 80 (phiếu TG1 G3b).</summary>
    internal static readonly string[] RemovedLocalAiEngines = ["whisper", "upscaler", "translator"];

    /// <summary>Engine ids removed in schema 81 (phiếu TG1 G3b).</summary>
    internal static readonly string[] RemovedFontGsIsoEngines = ["font", "ghostscript", "iso"];

    private static void InsertBefore(List<string> list, string id, string before)
    {
        if (list.Contains(id))
            return;
        var index = list.IndexOf(before);
        if (index < 0)
            list.Add(id);
        else
            list.Insert(index, id);
    }
}
