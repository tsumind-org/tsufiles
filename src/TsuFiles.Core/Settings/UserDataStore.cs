// Loads and saves settings.json, presets.json, profiles.json and history.json.
// Writes are atomic (temp file + replace) so a crash never leaves a half-written file.

using System.Text.Json;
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
    private readonly ISecretProtector? _secrets;

    /// <param name="secrets">Encrypts the PDF passwords of presets on disk; null where the system has none (Linux, macOS).</param>
    public UserDataStore(string directory, ILogger<UserDataStore>? log = null, ISecretProtector? secrets = null)
    {
        Directory = directory;
        _secrets = secrets;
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
    public List<Preset> Presets { get; private set; } = BuiltInData.CreatePresets();
    public List<ToolbarProfile> Profiles { get; private set; } = BuiltInData.CreateProfiles();
    public List<HistoryEntry> History { get; private set; } = [];

    /// <summary>Raised after settings were saved.</summary>
    public event EventHandler? SettingsChanged;

    /// <summary>Raised after presets or profiles were saved.</summary>
    public event EventHandler? LibraryChanged;

    /// <summary>Raised after a history entry was added or changed, or the history cleared.</summary>
    public event EventHandler? HistoryChanged;

    private string SettingsPath => Path.Combine(Directory, "settings.json");
    private string PresetsPath => Path.Combine(Directory, "presets.json");
    private string ProfilesPath => Path.Combine(Directory, "profiles.json");
    private string HistoryPath => Path.Combine(Directory, "history.json");

    /// <summary>Loads everything from disk, falling back to defaults for missing or corrupt files.</summary>
    public void Load()
    {
        CreateOwnerOnlyDirectory(Directory);
        // A new install is told by the file missing, not by Read returning null: a settings file that can't be read is an
        // existing user's, who keeps every field on. Only a new install gets the fields that are off by default.
        var fresh = !File.Exists(SettingsPath);
        Settings = Read(SettingsPath, TsuFilesJsonContext.Default.AppSettings) ?? new AppSettings();
        Settings.TurnedOffFields ??= [];
        if (fresh)
        {
            Settings.TurnedOffFields = FormatFields.All.Where(f => f.CanTurnOff && !f.OnByDefault).Select(f => f.Id).ToList();
            // TsuFiles (ADR-0003): bản cài mới mở bằng kiểu Cú đêm, sáng/tối theo hệ điều hành. Máy đã cài có settings.json
            // ghi rõ giao diện đang dùng nên không đổi.
            Settings.Theme.Style = ThemeStyle.NightOwl;
            Settings.Theme.Mode = ThemeMode.System;
        }
        Presets = Read(PresetsPath, TsuFilesJsonContext.Default.ListPreset) ?? BuiltInData.CreatePresets();
        Profiles = Read(ProfilesPath, TsuFilesJsonContext.Default.ListToolbarProfile) ?? BuiltInData.CreateProfiles();
        History = Read(HistoryPath, TsuFilesJsonContext.Default.ListHistoryEntry) ?? [];

        var plainPasswords = OpenPasswords();

        var schema = Settings.SchemaVersion;
        SettingsMigrations.Apply(Settings);
        var libraryChanged = File.Exists(ProfilesPath) && SettingsMigrations.ApplyToLibrary(schema, Presets, Profiles);
        EnsureConsistency();

        // Persist upgrades right away so they run once, even if the user never changes a setting.
        if (schema < AppSettings.CurrentSchemaVersion && File.Exists(SettingsPath))
            Write(SettingsPath, Settings, TsuFilesJsonContext.Default.AppSettings);
        if (libraryChanged || plainPasswords)
            WritePresets();
        if (libraryChanged)
            Write(ProfilesPath, Profiles, TsuFilesJsonContext.Default.ListToolbarProfile);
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

    public void SaveLibrary()
    {
        EnsureConsistency();
        WritePresets();
        Write(ProfilesPath, Profiles, TsuFilesJsonContext.Default.ListToolbarProfile);
        LibraryChanged?.Invoke(this, EventArgs.Empty);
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

    /// <summary>Replaces presets and profiles with factory defaults.</summary>
    public void ResetLibrary()
    {
        Presets = BuiltInData.CreatePresets();
        Profiles = BuiltInData.CreateProfiles();
        SaveLibrary();
    }

    /// <summary>
    /// Whether <see cref="ResetProfile"/> can put <paramref name="profile"/> back: only a built-in donut has a default
    /// state, and not when the reset would leave no profile for mixed selections (a built-in normal donut the user made
    /// the only mixed one).
    /// </summary>
    public bool CanResetProfile(ToolbarProfile profile) =>
        Profiles.Contains(profile)
        && BuiltInData.CreateProfiles().FirstOrDefault(p => p.Id == profile.Id) is { } builtIn
        && (builtIn.IsFallback || !profile.IsFallback || Profiles.Count(p => p.IsFallback) > 1);

    /// <summary>
    /// Puts one built-in donut back as a new library has it (name, slices of both faces and their order, extensions,
    /// normal or mixed) and leaves the other donuts alone. So no file type opens two donuts, an extension another normal donut takes
    /// now stays there. Presets are shared by every donut: the ones this donut drops stay in the library, edited ones
    /// keep their settings, and a built-in preset of its default slices that the user deleted comes back. A donut that
    /// changes kind moves to the border between the normal profiles and the mixed ones, the built-in mixed donut back
    /// to the head of the mixed ones (the catch-all).
    /// </summary>
    /// <returns>False when the profile can't be reset (<see cref="CanResetProfile"/>).</returns>
    public bool ResetProfile(ToolbarProfile profile)
    {
        if (!CanResetProfile(profile))
            return false;
        var builtIn = BuiltInData.CreateProfiles().Single(p => p.Id == profile.Id);
        RestoreBuiltInPresets([.. builtIn.PresetIds, .. builtIn.BackPresetIds ?? []]);

        // Extensions checked on a mixed-selection profile only limit that profile; they don't claim files.
        var claimed = Profiles.Where(p => p != profile && !p.IsFallback)
            .SelectMany(p => p.Extensions)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        profile.Name = "";
        profile.NameKey = builtIn.NameKey;
        profile.Extensions = builtIn.IsFallback ? builtIn.Extensions : builtIn.Extensions.Where(e => !claimed.Contains(e)).ToList();
        profile.PresetIds = builtIn.PresetIds;
        profile.BackPresetIds = builtIn.BackPresetIds ?? [];
        if (profile.IsFallback != builtIn.IsFallback)
        {
            profile.IsFallback = builtIn.IsFallback;
            Profiles.Remove(profile);
            var index = Profiles.FindIndex(p => p.IsFallback);
            Profiles.Insert(index < 0 ? Profiles.Count : index, profile);
        }
        SaveLibrary();
        return true;
    }

    /// <summary>Adds back the built-in presets among <paramref name="ids"/> that the library no longer has, and those a
    /// built-in group among them fans out, each after the built-in preset before it (as a new library orders them).</summary>
    private void RestoreBuiltInPresets(IEnumerable<string> ids)
    {
        var defaults = BuiltInData.CreatePresets();
        var members = ids.SelectMany(id => defaults.FirstOrDefault(p => p.Id == id) is { IsGroup: true } group ? group.SubPresetIds : []);
        foreach (var id in ids.Concat(members).Distinct().Where(id => FindPreset(id) is null).ToList())
        {
            var at = defaults.FindIndex(p => p.Id == id);
            if (at < 0)
                continue;
            var after = defaults.Take(at).Select(p => Presets.FindIndex(existing => existing.Id == p.Id)).LastOrDefault(i => i >= 0, -1);
            Presets.Insert(after + 1, defaults[at]);
        }
    }

    public Preset? FindPreset(string id) => Presets.FirstOrDefault(p => p.Id == id);

    /// <summary>The preset <paramref name="id"/> when it converts (a group or tool doesn't), for every place that runs one.</summary>
    public Preset? FindConversion(string id) => Presets.FirstOrDefault(p => p.Id == id && !p.IsGroup && !p.IsTool);

    /// <summary>
    /// Exports presets and profiles to a shareable JSON file, without PDF passwords or paths to one's own pictures.
    /// </summary>
    public void Export(string path) =>
        Write(path, new PresetBundle { Presets = [.. Presets.Select(p => p.ForSharing())], Profiles = Profiles },
            TsuFilesJsonContext.Default.PresetBundle);

    /// <summary>
    /// Imports presets and profiles from a bundle. Items with an existing id are replaced, new ones added.
    /// </summary>
    /// <returns>Number of imported presets + profiles.</returns>
    public int Import(string path)
    {
        using var stream = File.OpenRead(path);
        var bundle = JsonSerializer.Deserialize(stream, TsuFilesJsonContext.Default.PresetBundle)
                     ?? throw new InvalidDataException("Empty preset bundle.");

        foreach (var preset in bundle.Presets)
        {
            // A path to a picture in someone else's bundle is not one of ours to open (a network share, say).
            preset.Image.ForgetBackdropPictures();
            preset.Pdf.ProtectedPassword = null; // encrypted for another user: of no use here
            Presets.RemoveAll(p => p.Id == preset.Id);
            Presets.Add(preset);
        }
        // A bundle from a TsuFiles before back faces has none: a built-in donut gets its default one, as on loading.
        SettingsMigrations.AddBackFaces(Presets, bundle.Profiles);
        SettingsMigrations.RemoveHwp(Presets, bundle.Profiles); // the library itself has none since schema 82
        SettingsMigrations.Remove3dIcns(Presets, bundle.Profiles); // nor 3D models and ICNS since schema 83
        SettingsMigrations.RemoveNicheG4a(Presets, bundle.Profiles); // nor game packs, DST, FIT, WBPZ since schema 84
        SettingsMigrations.RemoveNicheG4b(bundle.Profiles); // nor FITS, DICOM, KRA, LIVP, Photo CD since schema 85
        SettingsMigrations.RemoveLivePhotoCreation(Presets, bundle.Profiles); // nor Live / Motion Photo making since 86
        SettingsMigrations.RemoveNicheEbooks(Presets, bundle.Profiles); // nor KEPUB, comics, HTMLZ / TXTZ, AZW4 since 87
        SettingsMigrations.RemoveKoreanArchives(bundle.Profiles); // nor ALZ, EGG since 88
        SettingsMigrations.RemoveUnconvertibleFormats(Presets, bundle.Profiles); // nor Pandoc markup, calibre-only e-books since 89
        // Mixed-selection profiles stay mixed: several may exist, and the catch-all is the first one with nothing
        // checked, so an imported one added at the end never replaces ours.
        foreach (var profile in bundle.Profiles)
        {
            Profiles.RemoveAll(p => p.Id == profile.Id);
            Profiles.Add(profile);
        }
        SaveLibrary();
        return bundle.Presets.Count + bundle.Profiles.Count;
    }

    /// <summary>
    /// Decrypts the PDF passwords just read. One that can't be (the file came from another computer or user) stays
    /// encrypted, and the preset refuses to write a PDF without it (<see cref="PdfOptions.PasswordLeftOut"/>).
    /// </summary>
    /// <returns>True when an older TsuFiles stored a password as text, so the file should be written again.</returns>
    private bool OpenPasswords()
    {
        var plain = false;
        foreach (var pdf in Presets.Select(p => p.Pdf).OfType<PdfOptions>())
        {
            if (string.IsNullOrEmpty(pdf.ProtectedPassword))
            {
                plain |= _secrets is not null && !string.IsNullOrEmpty(pdf.Password);
            }
            else if (_secrets?.Unprotect(pdf.ProtectedPassword) is { } password)
            {
                (pdf.Password, pdf.ProtectedPassword, pdf.PasswordLeftOut) = (password, null, false);
            }
            else
            {
                pdf.PasswordLeftOut = true;
                _log.LogWarning("The PDF password of a preset could not be decrypted here; it has to be entered again");
            }
        }
        return plain;
    }

    private void WritePresets() =>
        Write(PresetsPath, _secrets is null ? Presets : Presets.Select(ForDisk).ToList(), TsuFilesJsonContext.Default.ListPreset);

    /// <summary>
    /// <paramref name="preset"/> as it goes to disk: its PDF password encrypted. PasswordLeftOut goes with it, so a
    /// TsuFiles that doesn't know the encrypted password refuses the job instead of writing the PDF without one. When the
    /// system can't encrypt it (a profile not loaded), it is written as text, as before, rather than lost: the preset would
    /// otherwise stop working, and saving it again in the editor would make PDFs without a password. The next start
    /// encrypts it.
    /// </summary>
    private Preset ForDisk(Preset preset)
    {
        if (string.IsNullOrEmpty(preset.Pdf.Password))
            return preset;
        if (_secrets!.Protect(preset.Pdf.Password) is not { } encrypted)
        {
            _log.LogWarning("The PDF password of a preset could not be encrypted; it is saved as before until the next start");
            return preset;
        }
        var copy = preset.WithoutPassword(mark: true);
        copy.Pdf.ProtectedPassword = encrypted;
        return copy;
    }

    /// <summary>Removes dangling preset references and guarantees at least one mixed-selection profile.</summary>
    private void EnsureConsistency()
    {
        var ids = Presets.Select(p => p.Id).ToHashSet();
        foreach (var profile in Profiles)
        {
            profile.PresetIds = profile.PresetIds.Where(ids.Contains).Distinct().Take(ToolbarProfile.MaxSlices).ToList();
            // No back face known by now (a donut the user made, read from an older file): it has none.
            profile.BackPresetIds = (profile.BackPresetIds ?? []).Where(ids.Contains).Distinct().Take(ToolbarProfile.MaxSlices).ToList();
        }
        // A TsuFiles from before groups drops "kind" (and the presets) when it saves a group, which comes back as a
        // conversion to "group": still a group, now an empty one, rather than a conversion that can never run.
        foreach (var preset in Presets.Where(p => !p.IsGroup && p.TargetFormat == Preset.GroupTarget))
            preset.Kind = PresetKind.Group;
        // A group fans out conversions and tools (but never another group), each once, at most MaxSubPresets, and has no
        // target format an older TsuFiles could run it with.
        var actions = Presets.Where(p => !p.IsGroup).Select(p => p.Id).ToHashSet();
        foreach (var group in Presets.Where(p => p.IsGroup))
        {
            group.SubPresetIds = group.SubPresetIds.Where(actions.Contains).Distinct().Take(Preset.MaxSubPresets).ToList();
            group.TargetFormat = Preset.GroupTarget;
        }

        // Several mixed profiles are fine (each limited to the extensions checked on it); none is not.
        if (!Profiles.Any(p => p.IsFallback))
        {
            var mixed = BuiltInData.CreateProfiles().First(p => p.IsFallback);
            mixed.PresetIds = mixed.PresetIds.Where(ids.Contains).ToList();
            mixed.BackPresetIds = (mixed.BackPresetIds ?? []).Where(ids.Contains).ToList();
            Profiles.Add(mixed);
        }
    }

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

    /// <summary>Upgrades presets and profiles written with settings schema <paramref name="from"/>.</summary>
    /// <returns>True when something was added.</returns>
    public static bool ApplyToLibrary(int from, List<Preset> presets, List<ToolbarProfile> profiles)
    {
        var changed = false;
        // The fronts as read, before the steps below add slots to them: AddBackFaces compares these with the new defaults.
        var storedFronts = new Dictionary<string, List<string>>();
        foreach (var profile in profiles)
            storedFronts.TryAdd(profile.Id, [.. profile.PresetIds]);
        // v4: Markdown / TXT / HTML files get their own donut instead of the "mixed files" fallback. Skipped when
        //     the user already routes Markdown through a profile of their own.
        if (from < 4 && !profiles.Any(p => p.Id == "text" || (!p.IsFallback && p.Extensions.Contains("md", StringComparer.OrdinalIgnoreCase))))
        {
            var text = BuiltInData.ProfilesSchema58().Single(p => p.Id == "text");
            var ids = presets.Select(p => p.Id).ToHashSet();
            text.PresetIds = text.PresetIds.Where(ids.Contains).ToList();
            var fallback = profiles.FindIndex(p => p.IsFallback);
            profiles.Insert(fallback < 0 ? profiles.Count : fallback, text);
            changed = true;
        }

        // v5: spreadsheets and presentations get their own donuts (with XLSX / CSV targets) instead of sharing the
        //     documents donut, and the PDF donut drops targets only Word could produce (PDF → DOCX / HWPX / TXT).
        if (from < 5)
        {
            foreach (var preset in BuiltInData.SpreadsheetPresets().Where(p => presets.All(existing => existing.Id != p.Id)))
            {
                presets.Add(preset);
                changed = true;
            }

            var office = profiles.FirstOrDefault(p => p.Id == "office");
            var insertAt = office is null ? profiles.FindIndex(p => p.IsFallback) : profiles.IndexOf(office) + 1;
            var ids = presets.Select(p => p.Id).ToHashSet();
            foreach (var split in BuiltInData.ProfilesSchema58().Where(p => p.Id is "spreadsheets" or "presentations"))
            {
                if (profiles.Any(p => p.Id == split.Id))
                    continue;
                split.PresetIds = split.PresetIds.Where(ids.Contains).ToList();
                // The new donut takes over these extensions from the built-in documents donut, but not from
                // profiles the user made.
                changed |= office?.Extensions.RemoveAll(split.Extensions.Contains) > 0;
                if (profiles.Any(p => !p.IsFallback && p.Extensions.Intersect(split.Extensions, StringComparer.OrdinalIgnoreCase).Any()))
                    continue;
                insertAt = insertAt < 0 ? profiles.Count : insertAt;
                profiles.Insert(insertAt++, split);
                changed = true;
            }

            if (profiles.FirstOrDefault(p => p.Id == "pdf") is { } pdf)
                changed |= pdf.PresetIds.RemoveAll(id => id is "to-docx" or "to-hwpx" or "to-txt") > 0;
        }

        // v6: the rest of the format catalog (video, audio, e-books, archives, vector, CAD, fonts, more image and
        //     office formats). Built-in donuts learn their new extensions unless another donut already has them, the
        //     new donuts follow "text", PDF → DOCX is back on the PDF donut (built in now) and the mixed-files donut
        //     gets "compress into one ZIP".
        if (from < 6)
            changed |= AddCatalog(presets, profiles);

        // v7: conversions that already worked through another format but were on no donut: PDF → Markdown / EPUB
        //     (through DOCX), Word → PNG. It also added HWP as a target and HWP → JPG / EPUB, which schema 82 takes
        //     away again, so they are left out here (the migration stays the same when it runs twice).
        if (from < 7)
        {
            foreach (var (profile, preset, after) in Version7Offers)
                changed |= Offer(presets, profiles, profile, preset, after);
        }

        // v8: Settings → General has a default save location. "Same folder as the source" was the default until now,
        //     so presets still on it follow the new setting, which starts as the same folder: nothing moves until the
        //     user picks another default.
        if (from < 8)
        {
            foreach (var preset in presets.Where(p => p.Output.Location == OutputLocation.SameFolder))
            {
                preset.Output.Location = OutputLocation.Default;
                changed = true;
            }
        }

        // v9: PDF → one tall image (all pages stacked), on the PDF donut after JPG (issue #50), and a HEIC preset
        //     (written with FFmpeg), on no donut like AVIF.
        if (from < 9)
        {
            foreach (var id in new[] { "pdf-long-image", "to-heic" })
            {
                if (presets.Any(p => p.Id == id))
                    continue;
                presets.Add(BuiltInData.CreatePresets().Single(p => p.Id == id));
                changed = true;
            }
            changed |= Offer(presets, profiles, "pdf", "pdf-long-image", "to-jpg");
        }

        // v10: "Remove background" (signatures, stamps, logos → transparent PNG), on no donut like HEIC: users add it
        //      in Settings → Toolbar.
        if (from < 10 && presets.All(p => p.Id != "remove-background"))
        {
            presets.Add(BuiltInData.CreatePresets().Single(p => p.Id == "remove-background"));
            changed = true;
        }

        // v11: more document formats (Org, AsciiDoc, Typst, ... through Pandoc; flat OpenDocument, templates,
        //      ClarisWorks, ... through LibreOffice). Built-in donuts learn the new extensions unless another donut
        //      already has them. The e-books donut also got KEPUB after MOBI, which schema 87 takes away again: it is no
        //      longer added.
        if (from < 11)
            changed |= LearnExtensions(profiles, out _);

        // v12: HEVC / AV1 video, ALAC and the new audio formats (WavPack, TTA, APE, DSD, ...), and a subtitles donut
        //      after the audio donut. The video donut offers "MP4 HEVC" and "Extract subtitles".
        if (from < 12)
            changed |= AddCodecsAndSubtitles(presets, profiles);

        // v13: more image formats (APNG, MNG, QOI, DDS, DICOM, OpenEXR, …, Fujifilm's .hif): the images donut learns
        //      their extensions unless another donut already has them.
        if (from < 13)
            changed |= LearnExtensions(profiles, out _);

        // v14: structured data (JSON, YAML, TOML, XML, vCard) gets its own donut after "fonts", Outlook MSG joins
        //      the documents donut next to EML, and the spreadsheets donut gets JSON after CSV.
        if (from < 14)
            changed |= AddData(presets, profiles);

        // v15: 3D models (GLB, glTF, STL, OBJ, 3MF, PLY) got presets and their own donut after "data". Schema 83 took
        //      them out again: this step adds nothing any more, so a repeated migration stays a no-op.

        // v16: raster → SVG tracing ("Trace to SVG" in colour, "Line art to SVG" in black), on the images donut after
        //      PDF.
        if (from < 16)
        {
            foreach (var preset in BuiltInData.TracePresets().Where(p => presets.All(existing => existing.Id != p.Id)))
            {
                presets.Add(preset);
                changed = true;
            }
            changed |= Offer(presets, profiles, "images", "trace-svg", "to-pdf");
            changed |= Offer(presets, profiles, "images", "trace-line-art", "trace-svg");
        }

        // v17: rotate / flip presets and the "Rotate" / "Flip" groups that fan them out, on no donut, after "Remove
        // background" as in a new library. Present already but saved since by a TsuFiles before 17 (it reads and writes
        // an older schema, so back and forth between versions comes here again): that one dropped what it didn't
        // know, the rotation and the group, and left a preset that re-encodes unturned. Those parts are put back, the
        // user's own changes (name, quality, file names) stay.
        if (from < 17)
        {
            var at = presets.FindIndex(p => p.Id == "remove-background");
            at = at < 0 ? presets.Count : at + 1;
            foreach (var tool in BuiltInData.ImageToolPresets())
            {
                if (presets.FirstOrDefault(p => p.Id == tool.Id) is not { } existing)
                {
                    presets.Insert(Math.Min(at++, presets.Count), tool);
                    changed = true;
                }
                else if (tool.IsGroup && !existing.IsGroup)
                {
                    existing.Kind = PresetKind.Group;
                    existing.SubPresetIds = [.. tool.SubPresetIds];
                    existing.TargetFormat = tool.TargetFormat;
                    changed = true;
                }
                else if (!tool.IsGroup && !existing.Image.TurnsOrMirrors)
                {
                    existing.Image.Rotation = tool.Image.Rotation;
                    existing.Image.Flip = tool.Image.Flip;
                    changed = true;
                }
            }
        }

        // v18: PDF → PPTX ("PPTX (slides)", a picture of each page per slide), on the PDF donut after DOCX. The default
        //      PDF donut is full: one the user never changed takes it in place of TIFF, as a new library has it; a donut
        //      the user changed gets it when it has room.
        if (from < 18)
            changed |= AddPdfSlides(presets, profiles);
        // v19: "Extract frames" (every frame of a video as PNG or JPG pictures in a folder), on no donut, after "PPTX
        //      (slides)" or "Split PDF" as in a new library: a long video gives thousands of files, so users add them in
        //      Settings → Toolbar.
        if (from < 19)
        {
            var at = presets.FindIndex(p => p.Id == "pdf-slides");
            if (at < 0)
                at = presets.FindIndex(p => p.Id == "pdf-split");
            at = at < 0 ? presets.Count : at + 1;
            foreach (var preset in BuiltInData.FramePresets())
            {
                if (presets.Any(p => p.Id == preset.Id))
                    continue;
                presets.Insert(Math.Min(at++, presets.Count), preset);
                changed = true;
            }
        }
        // v20: "Compress PDF" (PDF → a smaller PDF), after "Split PDF" as in a new library, on no donut: the PDF donut
        //      is full. Present already but saved since by a TsuFiles before 20 (back and forth between versions): that
        //      one dropped the compression level and left a preset that copies the pages, so the level is put back.
        if (from < 20)
        {
            foreach (var compress in BuiltInData.PdfCompressionPresets())
            {
                if (presets.FirstOrDefault(p => p.Id == compress.Id) is { } existing)
                {
                    if (existing.Pdf.Compression == PdfCompression.None && existing.TargetFormat == compress.TargetFormat)
                    {
                        existing.Pdf.Compression = compress.Pdf.Compression;
                        changed = true;
                    }
                    continue;
                }
                var split = presets.FindIndex(p => p.Id == "pdf-split");
                presets.Insert(split < 0 ? presets.Count : split + 1, compress);
                changed = true;
            }
        }
        // v21: JPEG XR (.jxr, .wdp, .hdp; HDR screenshots of Windows): the images donut learns the extensions unless
        //      another donut already has them.
        if (from < 21)
            changed |= LearnExtensions(profiles, out _, ["jxr", "wdp", "hdp"]);
        // v22: FBX models (read only) opened from the 3D donut, which schema 83 took away: nothing to learn any more.
        // v23: MHTML web archives (.mhtml, .mht; read only) open from the text donut next to HTML, unless a donut of
        //      the user already takes them.
        if (from < 23)
            changed |= LearnExtensions(profiles, out _, ["mhtml", "mht"]);
        // v24: macro-enabled PowerPoint templates (.potm) open from the presentation donut next to POTX, unless a donut
        //      of the user already takes them.
        if (from < 24)
            changed |= LearnExtensions(profiles, out _, ["potm"]);
        // v25: geospatial vector data (Shapefile, GeoJSON, KML, KMZ, GPX) gets presets and its own donut after "models"
        //      (else after "data", else after "fonts"), with the extensions no donut of the user takes yet.
        if (from < 25)
            changed |= AddGeo(presets, profiles);
        // v26: interactive "Crop" tool, after "Remove background" as in a new library, on no donut: users add it in
        //      Settings → Toolbar. Present already but saved since by a TsuFiles before 26: that one read the unknown
        //      kind as a Group, dropped the target format and left an empty group. Kind and target format are put back,
        //      the user's own changes (name, file name pattern) stay.
        if (from < 26)
        {
            if (BuiltInData.CreatePresets().FirstOrDefault(p => p.Id == "tool-crop") is { } crop)
            {
                if (presets.FirstOrDefault(p => p.Id == "tool-crop") is not { } existing)
                {
                    var at = presets.FindIndex(p => p.Id == "remove-background");
                    presets.Insert(at < 0 ? presets.Count : at + 1, crop);
                    changed = true;
                }
                else if (existing.Kind != PresetKind.Tool)
                {
                    existing.Kind = PresetKind.Tool;
                    existing.TargetFormat = crop.TargetFormat;
                    existing.SubPresetIds = [];
                    changed = true;
                }
            }
        }
        // v27 taught the office donut OFD (.ofd); v79 took the format out again.
        // v28: "One ZIP" on the archives donut after "Extract", to pack several archives into one. A donut
        //      the user filled up, or a library without the preset, stays as it is.
        if (from < 28)
            changed |= Offer(presets, profiles, "archives", "zip-all", "extract");
        // v29: "Extract live video" (the video of a Live / Motion Photo as MP4), after "Extract frames" as in a new
        //      library, on no donut: the images donut is full. Present already but saved since by a TsuFiles before 29:
        //      that one dropped the option and left a plain MP4 preset, so it is put back. The images donut learned
        //      ".livp" too until schema 85 took iPhone LIVP packages out of TsuFiles.
        if (from < 29)
        {
            foreach (var motion in BuiltInData.MotionPhotoPresets())
            {
                if (presets.FirstOrDefault(p => p.Id == motion.Id) is { } existing)
                {
                    if (!existing.Media.ExtractMotionPhoto && existing.TargetFormat == motion.TargetFormat)
                    {
                        existing.Media.ExtractMotionPhoto = true;
                        changed = true;
                    }
                    continue;
                }
                var at = presets.FindIndex(p => p.Id == "extract-frames-jpg");
                presets.Insert(at < 0 ? presets.Count : at + 1, motion);
                changed = true;
            }
        }
        // v30: every donut gets a back face, which Tab (or the mouse wheel) flips the open donut to. A built-in donut
        //      whose front as read is still exactly the new default front gets the new default back face (except
        //      presentations, CAD, mixed and text, see AddBackFaces), any other built-in donut the schema 58 one (both
        //      with the presets the library still has), a donut the user made none; no front changes. Also at a later
        //      schema when a donut has no back face at all, not even an empty one: a TsuFiles before 30 saved the library
        //      since and dropped what it didn't know, so the built-in back faces come back. One the user emptied is
        //      saved empty and stays so.
        if (from < 30 || profiles.Any(p => p.BackPresetIds is null))
            changed |= AddBackFaces(presets, profiles, storedFronts);
        // v31: "Live Photo (iPhone)" and "Motion Photo (Android)" (a clip of a video as a moving photo) were added here.
        //      Schema 86 took making Live / Motion Photos out of TsuFiles: nothing is added any more.
        // v32: logs and script source, Video CD DAT and Workbench archives learn their donuts; custom claims stay put.
        //      Schema 84 took Workbench archives (.wbpz) out again: they are no longer learned.
        if (from < 32)
            changed |= LearnExtensions(profiles, out _, ["log", "py", "pac", "bat", "command", "dat"]);
        // v33: HAR network logs and raw H.265 / H.264 camera streams learn their donuts (custom claims stay put), and
        //      "Trim transparent borders" comes in after "Remove background".
        if (from < 33)
        {
            changed |= LearnExtensions(profiles, out _, ["har", "h265", "265", "hevc", "h264", "264"]);
            // "Trim transparent borders" after "Remove background", in the library and on the images donut's back face
            // when it has room and the user hasn't put it there.
            if (BuiltInData.TrimPresets().Single() is var trim && presets.All(p => p.Id != trim.Id))
            {
                var at = presets.FindIndex(p => p.Id == "remove-background");
                presets.Insert(at < 0 ? presets.Count : at + 1, trim);
                changed = true;
            }
            if (profiles.FirstOrDefault(p => p.Id == "images") is { BackPresetIds: { } back } images
                && !back.Contains("trim-transparent") && !images.PresetIds.Contains("trim-transparent")
                && back.Count < ToolbarProfile.MaxSlices)
            {
                var after = back.IndexOf("remove-background");
                back.Insert(after < 0 ? back.Count(id => id != "zip-all") : after + 1, "trim-transparent");
                changed = true;
            }
        }
        // v34: Lua scripts and CSS style sheets learn the text donut; custom claims stay put.
        if (from < 34)
            changed |= LearnExtensions(profiles, out _, ["lua", "css"]);
        // v35: HP-GL plot files learn their donut; custom claims stay put.
        if (from < 35)
            changed |= LearnExtensions(profiles, out _, ["plt", "hpgl", "hpg", "hgl"]);
        // v36: iCalendar (.ics, .ical) on the data donut, and "iCalendar" (CSV → ICS) after "vCard" on the back of the
        //      spreadsheets donut when it has room; custom claims stay put.
        if (from < 36)
        {
            changed |= LearnExtensions(profiles, out _, ["ics", "ical"]);
            changed |= AddCalendarPreset(presets, profiles);
        }
        // v37: everyday tools (compress image / video / audio, video from images, extract audio, merge videos / audio,
        //      remove metadata), after "Motion Photo (Android)" as in a new library, and on the back faces of the
        //      built-in donuts before "One ZIP" where they have room and the user hasn't put them there already.
        //      "Extract audio" replaces the plain M4A slice on the video donut's back.
        if (from < 37)
            changed |= AddMediaTools(presets, profiles);
        // v38: Tajima embroidery designs (.dst) learned the vector donut. Schema 84 took them out of TsuFiles: nothing to
        //      learn any more, so a repeated migration stays a no-op.
        // v39: PowerShell scripts (.ps1) learn the text donut; custom claims stay put.
        if (from < 39)
            changed |= LearnExtensions(profiles, out _, ["ps1"]);
        // v40: "Searchable PDF" (text recognition), after "Compress PDF" as in a new library, on no donut.
        if (from < 40 && !presets.Any(p => p.Id == "searchable-pdf"))
        {
            var at = presets.FindIndex(p => p.Id == "compress-pdf");
            presets.Insert(at < 0 ? presets.Count : at + 1, BuiltInData.OcrPresets().Single());
            changed = true;
        }
        // v41: PNG/JPEG download aliases learn the images donut; custom claims stay put.
        if (from < 41)
            changed |= LearnExtensions(profiles, out _, ["png_large", "jpg_large"]);
        // v42: the print studio for XLSX → PDF (a tool), after "Crop" as in a new library, and first on the back of the
        //      spreadsheets donut when it has room and the user hasn't put it on either face.
        if (from < 42)
        {
            const string id = "tool-sheet-studio";
            if (presets.All(p => p.Id != id))
            {
                var at = presets.FindIndex(p => p.Id == "tool-crop");
                presets.Insert(at < 0 ? presets.Count : at + 1, BuiltInData.CreatePresets().Single(p => p.Id == id));
                changed = true;
            }
            if (profiles.FirstOrDefault(p => p.Id == "spreadsheets") is { BackPresetIds: { } back } spreadsheets
                && !back.Contains(id) && !spreadsheets.PresetIds.Contains(id) && back.Count < ToolbarProfile.MaxSlices)
            {
                back.Insert(0, id);
                changed = true;
            }
        }
        // v43: FITS astronomy pictures (.fits, .fts) learned the images donut. Schema 85 took them out of TsuFiles: nothing
        //      to learn any more, so a repeated migration stays a no-op.
        // v44: CRI USM game videos (.usm) learn the video donut; custom claims stay put.
        if (from < 44)
            changed |= LearnExtensions(profiles, out _, ["usm"]);
        // v45: "Cut a clip" (a part of a video as a file of its own), after "Motion Photo (Android)" as in a new library,
        //      and first on the back of the video donut in place of FLAC (which stays in the library), when the user
        //      hasn't put it elsewhere on the donut and the face has room.
        //      Present already but saved since by a TsuFiles before 45: that one dropped the tool's name, which made it a
        //      crop, so it is put back. The user's own changes (name, file name pattern) stay.
        if (from < 45)
            changed |= AddClipTool(presets, profiles);
        // v46: one "Edit" slice on the back of the PDF donut fans out the common lossless page tools. Existing
        //      customised backs keep their layout; the group is offered at the start when there is room.
        if (from < 46)
        {
            var ids = new[] { "tool-pdf-crop", "tool-pdf-pages", "tool-pdf-add", "pdf-rotate-left", "pdf-rotate-right", "pdf-edit" };
            var defaults = BuiltInData.CreatePresets();
            foreach (var id in ids.Where(id => presets.All(p => p.Id != id)))
            {
                var item = defaults.Single(p => p.Id == id);
                var at = defaults.FindIndex(p => p.Id == id);
                var after = defaults.Take(at).Select(p => presets.FindIndex(existing => existing.Id == p.Id)).LastOrDefault(i => i >= 0, -1);
                presets.Insert(after + 1, item);
                changed = true;
            }
            if (profiles.FirstOrDefault(p => p.Id == "pdf") is { BackPresetIds: { } back } pdf
                && !pdf.PresetIds.Contains("pdf-edit") && !back.Contains("pdf-edit")
                && back.Count < ToolbarProfile.MaxSlices)
            {
                back.Insert(0, "pdf-edit");
                changed = true;
            }
        }
        // v47: .fon learns the fonts donut (and .fit learned the geospatial one until schema 84); custom claims stay put.
        if (from < 47)
            changed |= LearnExtensions(profiles, out _, ["fon"]);
        // v48: fragmented MP4 pieces (.m4s) learn the video donut; custom claims stay put.
        if (from < 48)
            changed |= LearnExtensions(profiles, out _, ["m4s"]);
        // v49: SQL (#607, which came without a migration), AutoHotkey, INI, RouterOS exports and .cmd batch scripts learn
        //      the text donut; custom claims stay put.
        if (from < 49)
            changed |= LearnExtensions(profiles, out _, ["sql", "ahk", "ini", "rsc", "cmd"]);
        // v50: Dahua DVR recordings (.dav) learn the video donut; custom claims stay put.
        if (from < 50)
            changed |= LearnExtensions(profiles, out _, ["dav"]);
        // v51: "Edit pictures" (size, format, turn and colour chosen each time, #584), after "Crop" as in a new library,
        //      and on the front of the images donut after "Half size" when that is there, the user hasn't put the tool
        //      elsewhere on the donut and the face has room.
        //      Present already but saved since by a TsuFiles before 45 (2.0): that one dropped the tool's name, which made it
        //      a crop, so it is put back. 2.1 keeps the name (the slice is greyed out there, as a tool it doesn't know).
        if (from < 51)
            changed |= AddImageEditTool(presets, profiles);
        // v52: "Pixelate / blur", after "Edit pictures" (else "Crop") as in a new library, and on the images donut after
        //      "Half size" (after "Edit pictures" when that follows it) when the front has room, else at the end of the
        //      back face when that has room. A front without "Half size" was laid out by the user and is left alone (the
        //      tool is in the library); one who put the tool somewhere on the donut keeps it there.
        //      Present already but saved since by a TsuFiles before 45 (2.0): that one dropped the tool's name, which made it
        //      a crop, so it is put back. 2.1 keeps the name (the slice is greyed out there, as a tool it doesn't know).
        if (from < 52)
            changed |= AddHideTool(presets, profiles);
        // v53: "Merge images" (#645), after "Merge audio" as in a new library, and on the back of the images donut before
        //      "Merge PDF" when the user hasn't put it on either face: in a free slot, or in place of "GIF" (which stays in
        //      the library) on a full face. Present already but saved since by a TsuFiles before 53: that one dropped the option and left a
        //      plain "same format" preset, so it is put back.
        if (from < 53)
            changed |= AddMergeImages(presets, profiles);
        // v54: the first part of split archives and files (.001, .7z.001, .zip.001, .tar.001, #653) learns the archive
        //      donut; custom claims stay put.
        if (from < 54)
            changed |= LearnExtensions(profiles, out _, ["001", "7z.001", "zip.001", "tar.001"]);
        // v55: Apple Voice Memos recordings (.qta, #646) learn the audio donut; custom claims stay put.
        if (from < 55)
            changed |= LearnExtensions(profiles, out _, ["qta"]);
        // v56: Bink videos (.bik, #751) learn the video donut; custom claims stay put.
        if (from < 56)
            changed |= LearnExtensions(profiles, out _, ["bik"]);
        // v57 brought the Whisper "Caption" preset; v80 took it out again.
        // v58: C, C++ and C# source files (#864, #828) learn the text donut; custom claims stay put. (Schema 58 may be
        //      renumbered if another change takes it first.)
        if (from < 58)
            changed |= LearnExtensions(profiles, out _, ["c", "h", "cpp", "cc", "cxx", "hpp", "hh", "hxx", "cs"]);
        // v59: "Crop video" (#830): its group and presets join the library after "Cut a clip". No donut gets a slot (#806:
        //      new defaults are for new installs); the user places it from the palette. (Schema 59 may be renumbered if
        //      another change takes it first.)
        if (from < 59)
            changed |= AddCropVideo(presets);
        // v60: the "Annotate" tool, in the palette only, after "Pixelate / blur" as in a new library (at the end
        //      without it).
        if (from < 60 && presets.All(p => p.Id != BuiltInData.AnnotateId))
        {
            var hide = presets.FindIndex(p => p.Id == BuiltInData.HidePresets().Single().Id);
            presets.InsertRange(hide < 0 ? presets.Count : hide + 1, BuiltInData.AnnotatePresets());
            changed = true;
        }
        // v61: Dart and HiveQL sources (#980, #997) learn the text donut (and Krita files learned the images donut until
        //      schema 85); custom claims stay put.
        if (from < 61)
            changed |= LearnExtensions(profiles, out _, ["dart", "hql"]);
        // v62: Minecraft packs and Modrinth modpacks (#824, #898) joined the library and the archives donut. Schema 84
        //      took them out of TsuFiles: this step adds nothing any more, so a repeated migration stays a no-op.
        // v63: "Pages per sheet" (#737): its group and presets join the library after the PDF "Edit" group (no donut gets
        //      a slot, #806). (Schema 63 may be renumbered if another change takes it first.)
        if (from < 63)
            changed |= AddPdfSheets(presets);
        // v64: the "Add background" tool, in the palette only, after "Annotate" as in a new library (at the end
        //      without it). (Schema 64 may be renumbered if another change takes it first.)
        if (from < 64 && presets.All(p => p.Id != BuiltInData.BackgroundId))
        {
            var annotate = presets.FindIndex(p => p.Id == BuiltInData.AnnotateId);
            presets.InsertRange(annotate < 0 ? presets.Count : annotate + 1, BuiltInData.BackgroundPresets());
            changed = true;
        }
        // v65: DBML database schemas (#854) learn the text donut; custom claims stay put. (Schema 65 may be renumbered if
        //      another change takes it first.)
        if (from < 65)
            changed |= LearnExtensions(profiles, out _, ["dbml"]);
        // v66: Krita's backups (.kra~, #1077) learned the images donut. Schema 85 took Krita files out of TsuFiles: nothing
        //      to learn any more.
        // v67: FLIC animations (.flc, .fli, #940) learn the video donut; custom claims stay put. (Schema 67 may be
        //      renumbered if another change takes it first.)
        if (from < 67)
            changed |= LearnExtensions(profiles, out _, ["flc", "fli"]);
        // v68: signed files (.p7m, #1010) learn the documents donut; custom claims stay put. (Schema 68 may be
        //      renumbered if another change takes it first.)
        if (from < 68)
            changed |= LearnExtensions(profiles, out _, ["p7m"]);
        // v69 brought the Translate preset (Ollama); v80 took it out again.
        // v70: JPEG .jif files (#1184) learn the images donut without taking custom claims.
        if (from < 70)
            changed |= LearnExtensions(profiles, out _, ["jif"]);
        // v71: Java source files (#1176) learn the text donut; custom claims stay put.
        if (from < 71)
            changed |= LearnExtensions(profiles, out _, ["java"]);
        // v72: the "Metadata" tool, in the palette only, after "Add background" as in a new library (at the end
        //      without it). (Schema 72 may be renumbered if another change takes it first.)
        if (from < 72 && presets.All(p => p.Id != BuiltInData.MetadataId))
        {
            var background = presets.FindIndex(p => p.Id == BuiltInData.BackgroundId);
            presets.InsertRange(background < 0 ? presets.Count : background + 1, BuiltInData.MetadataPresets());
            changed = true;
        }
        // v73 brought the Upscale tool (Upscayl); v80 took it out again.
        // v74 brought the Folders donut with its ISO image preset; v81 took them out again.
        // v78 (TsuFiles): text recognition reads Vietnamese unless a preset says otherwise. "eng" was the old default:
        //      it becomes "vie" where nobody can have meant it (recognition off, or a built-in preset). The user's own
        //      presets with recognition on keep their language.
        if (from < 78)
        {
            var builtIn = BuiltInData.CreatePresets().Select(p => p.Id).ToHashSet();
            foreach (var preset in presets.Where(p => p.Pdf.OcrLanguage == "eng" && (!p.Pdf.Ocr || builtIn.Contains(p.Id))))
            {
                preset.Pdf.OcrLanguage = "vie";
                changed = true;
            }
        }
        // v79 (TsuFiles, phiếu TG1 G3a): OFD (the Chinese fixed-layout format) is no longer read; donuts forget .ofd.
        if (from < 79)
            foreach (var profile in profiles)
                changed |= profile.Extensions.RemoveAll(e => string.Equals(e, "ofd", StringComparison.OrdinalIgnoreCase)) > 0;
        // v80 (TsuFiles, phiếu TG1 G3b): the local AI tools are gone (Whisper captions, Upscayl, Ollama translation).
        //      Their built-in presets leave the library and every donut; the user's own presets stay as they are.
        if (from < 80)
        {
            changed |= presets.RemoveAll(p => LocalAiPresets.Contains(p.Id)) > 0;
            foreach (var profile in profiles)
            {
                changed |= profile.PresetIds.RemoveAll(LocalAiPresets.Contains) > 0;
                changed |= profile.BackPresetIds?.RemoveAll(LocalAiPresets.Contains) > 0;
            }
        }
        // v81 (TsuFiles, phiếu TG1 G3b): the built-in font, EPS and ISO image presets leave the library and every donut.
        //      The built-in Fonts and Folders donuts go when nothing of the user's own is left on them; the user's own
        //      presets for these formats stay and say that no engine converts them.
        if (from < 81)
        {
            changed |= presets.RemoveAll(p => FontGsIsoPresets.Contains(p.Id)) > 0;
            foreach (var profile in profiles)
            {
                changed |= profile.PresetIds.RemoveAll(FontGsIsoPresets.Contains) > 0;
                changed |= profile.BackPresetIds?.RemoveAll(FontGsIsoPresets.Contains) > 0;
            }
            changed |= profiles.RemoveAll(p => p.Id is "fonts" or "folders"
                && p.PresetIds.All(id => id == "zip-all") && (p.BackPresetIds ?? []).All(id => id == "zip-all")) > 0;
        }
        // v82 (TsuFiles, phiếu TG1 G3a): HWP and HWPX are no formats of TsuFiles. Their built-in presets leave the
        //      library and every donut, donuts forget .hwp and .hwpx, and the built-in HWP donut goes when no extension
        //      of the user's own is left on it. The user's own presets for these formats stay and say no engine
        //      converts them.
        if (from < 82)
            changed |= RemoveHwp(presets, profiles);
        // v83 (TsuFiles, phiếu TG3 G3c): 3D models and macOS icons (ICNS) are no formats of TsuFiles. Their built-in
        //      presets leave the library and every donut, donuts forget their extensions, and the built-in 3D donut goes
        //      when no extension of the user's own is left on it. The user's own presets for these formats stay and say
        //      no engine converts them.
        if (from < 83)
            changed |= Remove3dIcns(presets, profiles);
        // v84 (TsuFiles, phiếu TG4 G4a): game packs (Minecraft, Modrinth), Tajima embroidery (.dst), Garmin FIT activities
        //      and ANSYS Workbench archives (.wbpz) are no formats of TsuFiles. Their built-in presets leave the library and
        //      every donut, and donuts forget their extensions. The user's own presets for them stay and say no engine
        //      converts them.
        if (from < 84)
            changed |= RemoveNicheG4a(presets, profiles);
        // v85 (TsuFiles, phiếu TG4 G4b): specialist pictures with readers of their own (FITS astronomy, DICOM medical
        //      scans, Krita KRA, iPhone LIVP packages) and Kodak Photo CD are no formats of TsuFiles. Donuts forget their
        //      extensions; no built-in preset targets them.
        if (from < 85)
            changed |= RemoveNicheG4b(profiles);
        // v86 (TsuFiles, phiếu TG4 G4c): making a Live / Motion Photo of a video clip is no feature of TsuFiles. Its
        //      built-in presets leave the library and every donut; taking the video out of one stays.
        if (from < 86)
            changed |= RemoveLivePhotoCreation(presets, profiles);
        // v87 (TsuFiles, phiếu TG4 G4d): Kobo KEPUB, comic book archives (CBZ, CBR, CB7, CBT, CBC), calibre's HTMLZ / TXTZ
        //      and Kindle Print Replica (AZW4) are no formats of TsuFiles. Their built-in presets leave the library and
        //      every donut, and donuts forget their extensions. The user's own presets for them stay and say no engine
        //      converts them.
        if (from < 87)
            changed |= RemoveNicheEbooks(presets, profiles);
        // v88 (TsuFiles, phiếu TG4 G4e): the Korean ALZip archives (.alz, .egg) are no formats of TsuFiles. Donuts forget
        //      their extensions; no built-in preset targets them.
        if (from < 88)
            changed |= RemoveKoreanArchives(profiles);
        // v89 (TsuFiles, phiếu TG4 G4f): the markup languages only Pandoc read (reStructuredText, LaTeX, Org, AsciiDoc,
        //      Typst, MediaWiki, DocBook, Jupyter, Textile, man pages, OPML) and the e-books only calibre read (CHM, LIT,
        //      LRF, PDB, PML, RB, SNB, TCR, OEB) have had no engine since phiếu TG1: they are no formats of TsuFiles any
        //      more. Donuts forget their extensions. The MOBI and AZW3 presets, which only calibre could do, leave the
        //      library and every donut: MOBI and AZW3 are read, no longer written. A preset of the user's own with one of
        //      these targets stays and says no engine converts it.
        if (from < 89)
            changed |= RemoveUnconvertibleFormats(presets, profiles);
        // v90 (TsuFiles, phiếu TG6): PDF → Word lays the text out as paragraphs and tables by default. The exact layout
        //      was the default until now and every preset was saved with it, so a preset cannot tell a choice from the old
        //      default: all of them move to flowing. The exact layout stays an option ("keep the pages for printing").
        //      An imported bundle keeps its layout: that is someone's choice.
        if (from < 90)
            changed |= FlowingWordLayout(presets);
        return changed;
    }

    /// <summary>Schema 90 on a library: presets with the exact PDF → Word layout (the old default) take the flowing one.</summary>
    internal static bool FlowingWordLayout(List<Preset> presets)
    {
        var changed = false;
        foreach (var preset in presets.Where(p => p.Pdf.WordLayout == PdfWordLayout.Exact))
        {
            preset.Pdf.WordLayout = PdfWordLayout.Flowing;
            changed = true;
        }
        return changed;
    }

    /// <summary>
    /// Schema 89 on a library, or on a bundle as it is imported: the extensions of the formats no engine converts any
    /// more (phiếu TG4 G4f) leave every donut, and the built-in MOBI and AZW3 presets the library and every donut.
    /// Returns true when something changed.
    /// </summary>
    internal static bool RemoveUnconvertibleFormats(List<Preset> presets, List<ToolbarProfile> profiles)
    {
        var changed = presets.RemoveAll(p => UnwritablePresets.Contains(p.Id)) > 0;
        foreach (var profile in profiles)
        {
            changed |= profile.PresetIds.RemoveAll(UnwritablePresets.Contains) > 0;
            changed |= profile.BackPresetIds?.RemoveAll(UnwritablePresets.Contains) > 0;
            changed |= profile.Extensions.RemoveAll(UnconvertibleExtensions.Contains) > 0;
        }
        return changed;
    }

    /// <summary>Built-in presets whose target no engine writes, removed in schema 89 (phiếu TG4 G4f).</summary>
    internal static readonly HashSet<string> UnwritablePresets = ["to-mobi", "to-azw3"];

    /// <summary>Extensions of the formats removed in schema 89 (phiếu TG4 G4f).</summary>
    internal static readonly HashSet<string> UnconvertibleExtensions = new(
    [
        "rst", "tex", "latex", "org", "adoc", "asciidoc", "typ", "mediawiki", "wiki", "dbk", "docbook", "ipynb", "textile",
        "man", "opml", "chm", "lit", "lrf", "pdb", "pml", "rb", "snb", "tcr", "oeb", "opf",
    ], StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Schema 88 on a library, or on a bundle as it is imported: the extensions of the ALZip archives removed in phiếu
    /// TG4 G4e leave every donut. Returns true when something changed.
    /// </summary>
    internal static bool RemoveKoreanArchives(List<ToolbarProfile> profiles)
    {
        var changed = false;
        foreach (var profile in profiles)
            changed |= profile.Extensions.RemoveAll(KoreanArchiveExtensions.Contains) > 0;
        return changed;
    }

    /// <summary>Extensions of the ALZip archive formats removed in schema 88 (phiếu TG4 G4e).</summary>
    internal static readonly HashSet<string> KoreanArchiveExtensions = new(["alz", "egg"], StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Schema 87 on a library, or on a bundle as it is imported: the built-in KEPUB and CBZ presets and the extensions of
    /// the e-book formats removed in phiếu TG4 G4d leave. Returns true when something changed.
    /// </summary>
    internal static bool RemoveNicheEbooks(List<Preset> presets, List<ToolbarProfile> profiles)
    {
        var changed = presets.RemoveAll(p => NicheEbookPresets.Contains(p.Id)) > 0;
        foreach (var profile in profiles)
        {
            changed |= profile.PresetIds.RemoveAll(NicheEbookPresets.Contains) > 0;
            changed |= profile.BackPresetIds?.RemoveAll(NicheEbookPresets.Contains) > 0;
            changed |= profile.Extensions.RemoveAll(NicheEbookExtensions.Contains) > 0;
        }
        return changed;
    }

    /// <summary>Built-in e-book presets removed in schema 87 (phiếu TG4 G4d).</summary>
    internal static readonly HashSet<string> NicheEbookPresets = ["to-kepub", "to-cbz"];

    /// <summary>Extensions of the e-book formats removed in schema 87 (phiếu TG4 G4d).</summary>
    internal static readonly HashSet<string> NicheEbookExtensions =
        new(["kepub.epub", "kepub", "cbz", "cbr", "cb7", "cbt", "cbc", "htmlz", "txtz", "azw4"], StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Schema 86 on a library, or on a bundle as it is imported: the built-in presets that made a Live / Motion Photo
    /// of a video (phiếu TG4 G4c) leave the library and every donut. Returns true when something changed.
    /// </summary>
    internal static bool RemoveLivePhotoCreation(List<Preset> presets, List<ToolbarProfile> profiles)
    {
        var changed = presets.RemoveAll(p => LivePhotoCreationPresets.Contains(p.Id)) > 0;
        foreach (var profile in profiles)
        {
            changed |= profile.PresetIds.RemoveAll(LivePhotoCreationPresets.Contains) > 0;
            changed |= profile.BackPresetIds?.RemoveAll(LivePhotoCreationPresets.Contains) > 0;
        }
        return changed;
    }

    /// <summary>Built-in presets that made a Live / Motion Photo, removed in schema 86 (phiếu TG4 G4c).</summary>
    internal static readonly HashSet<string> LivePhotoCreationPresets = ["live-photo-iphone", "motion-photo-android"];

    /// <summary>
    /// Schema 85 on a library, or on a bundle as it is imported: the extensions of the formats removed in phiếu TG4 G4b
    /// leave every donut. Returns true when something changed.
    /// </summary>
    internal static bool RemoveNicheG4b(List<ToolbarProfile> profiles)
    {
        var changed = false;
        foreach (var profile in profiles)
            changed |= profile.Extensions.RemoveAll(NicheG4bExtensions.Contains) > 0;
        return changed;
    }

    /// <summary>Extensions of the formats removed in schema 85 (phiếu TG4 G4b).</summary>
    internal static readonly HashSet<string> NicheG4bExtensions =
        new(["fits", "fts", "dcm", "dicom", "kra", "kra~", "livp", "pcd"], StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Schema 84 on a library, or on a bundle as it is imported (a bundle from an older TsuFiles isn't migrated):
    /// built-in game pack presets and the extensions of the formats removed in phiếu TG4 G4a leave. Returns true when
    /// something changed.
    /// </summary>
    internal static bool RemoveNicheG4a(List<Preset> presets, List<ToolbarProfile> profiles)
    {
        var changed = presets.RemoveAll(p => NicheG4aPresets.Contains(p.Id)) > 0;
        foreach (var profile in profiles)
        {
            changed |= profile.PresetIds.RemoveAll(NicheG4aPresets.Contains) > 0;
            changed |= profile.BackPresetIds?.RemoveAll(NicheG4aPresets.Contains) > 0;
            changed |= profile.Extensions.RemoveAll(NicheG4aExtensions.Contains) > 0;
        }
        return changed;
    }

    /// <summary>Built-in game pack presets removed in schema 84 (phiếu TG4 G4a).</summary>
    internal static readonly HashSet<string> NicheG4aPresets = ["to-mcpack", "to-mcaddon", "to-mcworld", "to-mctemplate", "to-mrpack"];

    /// <summary>Extensions of the formats removed in schema 84 (phiếu TG4 G4a).</summary>
    internal static readonly HashSet<string> NicheG4aExtensions =
        new(["mcpack", "mcaddon", "mcworld", "mctemplate", "mrpack", "dst", "fit", "wbpz"], StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Schema 83 on a library, or on a bundle as it is imported (a bundle from an older TsuFiles isn't migrated):
    /// built-in 3D and ICNS presets, their extensions and the built-in 3D donut leave. Returns true when something changed.
    /// </summary>
    internal static bool Remove3dIcns(List<Preset> presets, List<ToolbarProfile> profiles)
    {
        var changed = presets.RemoveAll(p => Model3dIcnsPresets.Contains(p.Id)) > 0;
        foreach (var profile in profiles)
        {
            changed |= profile.PresetIds.RemoveAll(Model3dIcnsPresets.Contains) > 0;
            changed |= profile.BackPresetIds?.RemoveAll(Model3dIcnsPresets.Contains) > 0;
            changed |= profile.Extensions.RemoveAll(Model3dIcnsExtensions.Contains) > 0;
        }
        changed |= profiles.RemoveAll(p => p.Id == "models" && p.Extensions.Count == 0) > 0;
        return changed;
    }

    /// <summary>Built-in 3D model and ICNS presets removed in schema 83 (phiếu TG3 G3c).</summary>
    internal static readonly HashSet<string> Model3dIcnsPresets = ["to-glb", "to-gltf", "to-stl", "to-obj", "to-3mf", "to-ply", "to-icns"];

    /// <summary>Extensions of the 3D model and ICNS formats removed in schema 83 (phiếu TG3 G3c).</summary>
    internal static readonly HashSet<string> Model3dIcnsExtensions =
        new(["glb", "gltf", "stl", "obj", "3mf", "ply", "fbx", "icns"], StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Schema 82 on a library, or on a bundle as it is imported (a bundle from an older TsuFiles isn't migrated):
    /// built-in HWP presets, HWP extensions and the built-in HWP donut leave. Returns true when something changed.
    /// </summary>
    internal static bool RemoveHwp(List<Preset> presets, List<ToolbarProfile> profiles)
    {
        var changed = presets.RemoveAll(p => HwpPresets.Contains(p.Id)) > 0;
        foreach (var profile in profiles)
        {
            changed |= profile.PresetIds.RemoveAll(HwpPresets.Contains) > 0;
            changed |= profile.BackPresetIds?.RemoveAll(HwpPresets.Contains) > 0;
            changed |= profile.Extensions.RemoveAll(e => e.Equals("hwp", StringComparison.OrdinalIgnoreCase)
                                                         || e.Equals("hwpx", StringComparison.OrdinalIgnoreCase)) > 0;
        }
        changed |= profiles.RemoveAll(p => p.Id == "hwp" && p.Extensions.Count == 0) > 0;
        return changed;
    }

    /// <summary>Built-in HWP and HWPX presets removed in schema 82 (phiếu TG1 G3a).</summary>
    internal static readonly HashSet<string> HwpPresets = ["to-hwpx", "to-hwp"];

    /// <summary>Built-in presets of the local AI tools removed in schema 80 (phiếu TG1 G3b).</summary>
    internal static readonly HashSet<string> LocalAiPresets = ["caption-video", "translate", "tool-upscale"];

    /// <summary>Built-in font, EPS and ISO image presets removed in schema 81 (phiếu TG1 G3b).</summary>
    internal static readonly HashSet<string> FontGsIsoPresets = ["to-ttf", "to-otf", "to-woff", "to-woff2", "to-eot", "to-eps", "to-iso"];

    private static bool AddPdfSheets(List<Preset> presets)
    {
        var at = presets.FindIndex(p => p.Id == "pdf-edit");
        at = at < 0 ? presets.Count : at + 1;
        var changed = false;
        foreach (var preset in BuiltInData.PdfSheetPresets())
        {
            if (presets.FirstOrDefault(p => p.Id == preset.Id) is { } existing)
            {
                // Saved since by an older TsuFiles, which dropped the option and left a plain PDF preset.
                if (preset.Pdf.MakesSheets && !existing.Pdf.MakesSheets && existing.TargetFormat == preset.TargetFormat)
                {
                    existing.Pdf.PagesPerSheet = preset.Pdf.PagesPerSheet;
                    changed = true;
                }
                at = presets.IndexOf(existing) + 1;
                continue;
            }
            presets.Insert(at++, preset);
            changed = true;
        }
        return changed;
    }

    private static bool AddCropVideo(List<Preset> presets)
    {
        var at = presets.FindIndex(p => p.Id == "tool-clip");
        at = at < 0 ? presets.Count : at + 1;
        var changed = false;
        foreach (var preset in BuiltInData.CropVideoPresets())
        {
            if (presets.FirstOrDefault(p => p.Id == preset.Id) is { } existing)
            {
                // Saved since by an older TsuFiles, which dropped the option and left a plain "same format" preset.
                if (preset.CropsVideo && !existing.CropsVideo && existing.TargetFormat == preset.TargetFormat)
                {
                    existing.Media.CropFrame = preset.Media.CropFrame;
                    changed = true;
                }
                at = presets.IndexOf(existing) + 1;
                continue;
            }
            presets.Insert(at++, preset);
            changed = true;
        }
        return changed;
    }

    private static bool AddMergeImages(List<Preset> presets, List<ToolbarProfile> profiles)
    {
        var changed = false;
        var merge = BuiltInData.MergeImagesPresets().Single();
        if (presets.FirstOrDefault(p => p.Id == merge.Id) is { } existing)
        {
            if (!existing.Image.JoinIntoOne && existing.TargetFormat == merge.TargetFormat)
            {
                existing.Image.JoinIntoOne = true;
                changed = true;
            }
        }
        else
        {
            var at = presets.FindLastIndex(p => p.Id is "remove-metadata" or "merge-audio" or "merge-videos");
            presets.Insert(at < 0 ? presets.Count : at + 1, merge);
            changed = true;
        }
        if (profiles.FirstOrDefault(p => p.Id == "images") is not { BackPresetIds: { } back } images
            || back.Contains(merge.Id) || images.PresetIds.Contains(merge.Id))
            return changed;
        if (back.Count < ToolbarProfile.MaxSlices)
        {
            InsertBefore(back, merge.Id, back.Contains("merge-pdf") ? "merge-pdf" : "zip-all");
            return true;
        }
        var gif = back.IndexOf("to-gif");
        if (gif < 0)
            return changed;
        back[gif] = merge.Id;
        return true;
    }

    private static bool AddCalendarPreset(List<Preset> presets, List<ToolbarProfile> profiles)
    {
        var changed = false;
        if (presets.All(p => p.Id != "to-ics"))
        {
            var preset = BuiltInData.DataPresets().Single(p => p.Id == "to-ics");
            var after = presets.FindIndex(p => p.Id == "to-vcf");
            presets.Insert(after < 0 ? presets.Count : after + 1, preset);
            changed = true;
        }

        if (profiles.FirstOrDefault(p => p.Id == "spreadsheets") is { BackPresetIds: { } back }
            && !back.Contains("to-ics") && back.Count < ToolbarProfile.MaxSlices)
        {
            var after = back.IndexOf("to-vcf");
            var beforeZip = back.IndexOf("zip-all");
            back.Insert(after >= 0 ? after + 1 : beforeZip >= 0 ? beforeZip : back.Count, "to-ics");
            changed = true;
        }
        return changed;
    }

    /// <summary>Where schema 37 offers its tools: (donut, presets for its back face).</summary>
    private static readonly (string Profile, string[] Presets)[] Version37Offers =
    [
        ("images", ["compress-image", "remove-metadata"]),
        ("pdf", ["remove-metadata"]),
        ("video", ["compress-video", "merge-videos", "extract-audio"]),
        ("audio", ["compress-audio", "merge-audio", "remove-metadata"]),
    ];

    private static bool AddMediaTools(List<Preset> presets, List<ToolbarProfile> profiles)
    {
        var changed = false;
        var at = presets.FindLastIndex(p => p.Id is "motion-photo-android" or "live-photo-iphone" or "extract-motion");
        at = at < 0 ? presets.Count : at + 1;
        foreach (var tool in BuiltInData.MediaToolPresets())
        {
            if (presets.Any(p => p.Id == tool.Id))
                continue;
            presets.Insert(Math.Min(at++, presets.Count), tool);
            changed = true;
        }
        foreach (var (profileId, ids) in Version37Offers)
        {
            if (profiles.FirstOrDefault(p => p.Id == profileId) is not { BackPresetIds: { } back } profile)
                continue;
            // "Extract audio" writes the same M4A as the plain M4A slice, copying the sound where it can: it takes that
            // slice's place on the video donut's back, or comes in with the other tools when there is room.
            if (profileId == "video" && !back.Contains("extract-audio") && !profile.PresetIds.Contains("extract-audio")
                && presets.Any(p => p.Id == "extract-audio"))
            {
                var m4a = back.IndexOf("to-m4a");
                if (m4a >= 0)
                {
                    back[m4a] = "extract-audio";
                    changed = true;
                }
            }
            foreach (var id in ids)
            {
                if (back.Contains(id) || profile.PresetIds.Contains(id) || back.Count >= ToolbarProfile.MaxSlices
                    || presets.All(p => p.Id != id))
                    continue;
                InsertBefore(back, id, "zip-all");
                changed = true;
            }
        }
        return changed;
    }

    /// <summary>
    /// Gives each built-in donut without a back face (<see cref="ToolbarProfile.BackPresetIds"/> null) one, with only the
    /// presets in <paramref name="presets"/>: the new default back face when its front is exactly the new default front
    /// (same ids, same order) and no existing library can have that front by default, the schema 58 one otherwise. The
    /// front is the one in <paramref name="storedFronts"/> (as read, before migrations added slots), else the current
    /// one. Donuts the user made are left for <see cref="UserDataStore"/> to give an empty one. Returns true when one
    /// was added.
    /// </summary>
    internal static bool AddBackFaces(List<Preset> presets, IEnumerable<ToolbarProfile> profiles,
        IReadOnlyDictionary<string, List<string>>? storedFronts = null)
    {
        var frozen = BuiltInData.ProfilesSchema58().ToDictionary(p => p.Id);
        var current = BuiltInData.CreateProfiles().ToDictionary(p => p.Id);
        var ids = presets.Select(p => p.Id).ToHashSet();
        var changed = false;
        foreach (var profile in profiles.Where(p => p.BackPresetIds is null && frozen.ContainsKey(p.Id)))
        {
            var front = storedFronts?.GetValueOrDefault(profile.Id) ?? profile.PresetIds;
            // A donut no new library gets (HWP, schema 82) keeps its schema 58 back face.
            var fresh = current.GetValueOrDefault(profile.Id) ?? frozen[profile.Id];
            // CAD, mixed and vector have the same front in both layouts, so the front can't tell a new library from an
            // existing one; their schema 58 back faces hold every slot of the new ones. (Presentations and text were
            // such donuts until HWP left their new fronts with schema 82.)
            var isNew = front.SequenceEqual(fresh.PresetIds)
                        && !fresh.PresetIds.SequenceEqual(frozen[profile.Id].PresetIds);
            profile.BackPresetIds = ((isNew ? fresh : frozen[profile.Id]).BackPresetIds ?? []).Where(ids.Contains).ToList();
            changed = true;
        }
        return changed;
    }

    private static bool AddClipTool(List<Preset> presets, List<ToolbarProfile> profiles)
    {
        var changed = false;
        var clip = BuiltInData.ClipPresets().Single();
        if (presets.FirstOrDefault(p => p.Id == clip.Id) is { } existing)
        {
            if (!existing.IsClipTool)
            {
                existing.Kind = PresetKind.Tool;
                existing.Tool = Preset.ClipTool;
                existing.TargetFormat = clip.TargetFormat;
                existing.SubPresetIds = [];
                changed = true;
            }
        }
        else
        {
            var at = presets.FindLastIndex(p => p.Id is "motion-photo-android" or "live-photo-iphone" or "extract-motion");
            presets.Insert(at < 0 ? presets.Count : at + 1, clip);
            changed = true;
        }
        if (profiles.FirstOrDefault(p => p.Id == "video") is { BackPresetIds: { } back } video
            && !back.Contains(clip.Id) && !video.PresetIds.Contains(clip.Id))
        {
            changed |= back.Remove("to-flac");
            if (back.Count < ToolbarProfile.MaxSlices)
            {
                back.Insert(0, clip.Id);
                changed = true;
            }
        }
        return changed;
    }

    private static bool AddImageEditTool(List<Preset> presets, List<ToolbarProfile> profiles)
    {
        var changed = false;
        var edit = BuiltInData.ImageEditPresets().Single();
        if (presets.FirstOrDefault(p => p.Id == edit.Id) is { } existing)
        {
            if (!existing.IsImageEditTool)
            {
                existing.Kind = PresetKind.Tool;
                existing.Tool = Preset.ImageEditTool;
                existing.SubPresetIds = [];
                if (existing.TargetFormat == Preset.GroupTarget)
                    existing.TargetFormat = edit.TargetFormat;
                changed = true;
            }
        }
        else
        {
            var at = presets.FindIndex(p => p.Id == "tool-crop");
            presets.Insert(at < 0 ? presets.Count : at + 1, edit);
            changed = true;
        }
        // Next to "Half size", the resize it does more of: a front without it was laid out by the user and stays so.
        if (profiles.FirstOrDefault(p => p.Id == "images") is { } images
            && images.PresetIds.IndexOf("half-size") is >= 0 and var half
            && !images.PresetIds.Contains(edit.Id) && images.BackPresetIds?.Contains(edit.Id) != true
            && images.PresetIds.Count < ToolbarProfile.MaxSlices)
        {
            images.PresetIds.Insert(half + 1, edit.Id);
            changed = true;
        }
        return changed;
    }

    private static bool AddHideTool(List<Preset> presets, List<ToolbarProfile> profiles)
    {
        var changed = false;
        var hide = BuiltInData.HidePresets().Single();
        if (presets.FirstOrDefault(p => p.Id == hide.Id) is { } existing)
        {
            if (!existing.IsHideTool)
            {
                existing.Kind = PresetKind.Tool;
                existing.Tool = Preset.HideTool;
                existing.SubPresetIds = [];
                if (existing.TargetFormat == Preset.GroupTarget)
                    existing.TargetFormat = hide.TargetFormat;
                changed = true;
            }
        }
        else
        {
            var at = presets.FindIndex(p => p.Id == "tool-image-edit") is >= 0 and var edit
                ? edit
                : presets.FindIndex(p => p.Id == "tool-crop");
            presets.Insert(at < 0 ? presets.Count : at + 1, hide);
            changed = true;
        }
        if (profiles.FirstOrDefault(p => p.Id == "images") is not { } images
            || images.PresetIds.Contains(hide.Id) || images.BackPresetIds?.Contains(hide.Id) == true)
            return changed;
        var front = images.PresetIds;
        // Next to the other everyday edits: "Half size", and "Edit pictures" when it follows it. A front without "Half
        // size" was laid out by the user and stays so, with the back face.
        var after = front.IndexOf("half-size");
        if (after < 0)
            return changed;
        if (after + 1 < front.Count && front[after + 1] == "tool-image-edit")
            after++;
        if (front.Count < ToolbarProfile.MaxSlices)
        {
            front.Insert(after + 1, hide.Id);
            return true;
        }
        if (images.BackPresetIds is { } back && back.Count < ToolbarProfile.MaxSlices)
        {
            InsertBefore(back, hide.Id, "zip-all");
            return true;
        }
        return changed;
    }

    private static bool AddGeo(List<Preset> presets, List<ToolbarProfile> profiles)
    {
        var changed = false;
        foreach (var preset in BuiltInData.GeoPresets().Where(p => presets.All(existing => existing.Id != p.Id)))
        {
            presets.Add(preset);
            changed = true;
        }
        // Only the geospatial extensions: others a user removed from a built-in donut stay removed.
        changed |= LearnExtensions(profiles, out var claimed, BuiltInData.GeoProfile().Extensions);
        if (profiles.Any(p => p.Id == "geo"))
            return changed;

        var geo = BuiltInData.ProfilesSchema58().Single(p => p.Id == "geo");
        // Only the extensions no donut of the user takes yet.
        geo.Extensions = geo.Extensions.Where(claimed.Add).ToList();
        if (geo.Extensions.Count == 0)
            return changed;
        var ids = presets.Select(p => p.Id).ToHashSet();
        geo.PresetIds = geo.PresetIds.Where(ids.Contains).ToList();
        var after = profiles.FindIndex(p => p.Id == "models");
        if (after < 0)
            after = profiles.FindIndex(p => p.Id == "data");
        if (after < 0)
            after = profiles.FindIndex(p => p.Id == "fonts");
        var insertAt = after >= 0 ? after + 1 : profiles.FindIndex(p => p.IsFallback);
        profiles.Insert(insertAt < 0 ? profiles.Count : insertAt, geo);
        return true;
    }

    private static bool AddPdfSlides(List<Preset> presets, List<ToolbarProfile> profiles)
    {
        var changed = false;
        if (presets.All(p => p.Id != "pdf-slides"))
        {
            var at = presets.FindIndex(p => p.Id == "pdf-split");
            presets.Insert(at < 0 ? presets.Count : at + 1, BuiltInData.PdfSlidesPresets().Single());
            changed = true;
        }
        if (profiles.FirstOrDefault(p => p.Id == "pdf") is { } pdf && pdf.PresetIds.SequenceEqual(BuiltInData.PdfDonutBefore18))
        {
            pdf.PresetIds = [.. BuiltInData.PdfDonut];
            return true;
        }
        return Offer(presets, profiles, "pdf", "pdf-slides", "to-docx") || changed;
    }

    private static bool AddData(List<Preset> presets, List<ToolbarProfile> profiles)
    {
        var changed = false;
        foreach (var preset in BuiltInData.DataPresets().Where(p => presets.All(existing => existing.Id != p.Id)))
        {
            presets.Add(preset);
            changed = true;
        }
        changed |= LearnExtensions(profiles, out var claimed);

        if (profiles.All(p => p.Id != "data"))
        {
            var data = BuiltInData.ProfilesSchema58().Single(p => p.Id == "data");
            // Only the extensions no donut of the user takes yet.
            data.Extensions = data.Extensions.Where(claimed.Add).ToList();
            if (data.Extensions.Count > 0)
            {
                var presetIds = presets.Select(p => p.Id).ToHashSet();
                data.PresetIds = data.PresetIds.Where(presetIds.Contains).ToList();
                var fonts = profiles.FindIndex(p => p.Id == "fonts");
                var insertAt = fonts >= 0 ? fonts + 1 : profiles.FindIndex(p => p.IsFallback);
                profiles.Insert(insertAt < 0 ? profiles.Count : insertAt, data);
                changed = true;
            }
        }

        changed |= Offer(presets, profiles, "spreadsheets", "to-json", "to-csv");
        return changed;
    }

    private static bool AddCodecsAndSubtitles(List<Preset> presets, List<ToolbarProfile> profiles)
    {
        var changed = false;
        foreach (var preset in BuiltInData.CodecAndSubtitlePresets().Where(p => presets.All(existing => existing.Id != p.Id)))
        {
            presets.Add(preset);
            changed = true;
        }
        changed |= LearnExtensions(profiles, out var claimed);

        if (profiles.All(p => p.Id != "subtitles"))
        {
            var subtitles = BuiltInData.ProfilesSchema58().Single(p => p.Id == "subtitles");
            subtitles.Extensions = subtitles.Extensions.Where(claimed.Add).ToList();
            if (subtitles.Extensions.Count > 0)
            {
                var ids = presets.Select(p => p.Id).ToHashSet();
                subtitles.PresetIds = subtitles.PresetIds.Where(ids.Contains).ToList();
                var audio = profiles.FindIndex(p => p.Id == "audio");
                var insertAt = audio >= 0 ? audio + 1 : profiles.FindIndex(p => p.IsFallback);
                profiles.Insert(insertAt < 0 ? profiles.Count : insertAt, subtitles);
                changed = true;
            }
        }

        changed |= Offer(presets, profiles, "video", "mp4-hevc", "mp4-720");
        changed |= Offer(presets, profiles, "video", "extract-subtitles", "to-mp3");
        return changed;
    }

    /// <summary>
    /// Adds the default extensions of the built-in donuts that no donut of the user takes yet.
    /// </summary>
    /// <param name="claimed">Every extension a donut takes afterwards.</param>
    /// <param name="only">Learn only these (the ones a version added), not others the user removed from a donut since.</param>
    private static bool LearnExtensions(List<ToolbarProfile> profiles, out HashSet<string> claimed, IReadOnlyCollection<string>? only = null)
    {
        var changed = false;
        // Extensions checked on a mixed-selection profile only limit that profile; they don't claim files.
        claimed = profiles.Where(p => !p.IsFallback).SelectMany(p => p.Extensions).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var defaults = BuiltInData.CreateProfiles().ToDictionary(p => p.Id);
        foreach (var profile in profiles.Where(p => !p.IsFallback && defaults.ContainsKey(p.Id)))
        {
            foreach (var extension in defaults[profile.Id].Extensions.Where(e => only is null || only.Contains(e)).Where(claimed.Add))
            {
                profile.Extensions.Add(extension);
                changed = true;
            }
        }
        return changed;
    }

    private static bool AddCatalog(List<Preset> presets, List<ToolbarProfile> profiles)
    {
        var changed = false;
        foreach (var preset in BuiltInData.CatalogPresets().Where(p => presets.All(existing => existing.Id != p.Id)))
        {
            presets.Add(preset);
            changed = true;
        }
        var presetIds = presets.Select(p => p.Id).ToHashSet();
        changed |= LearnExtensions(profiles, out var claimed);

        var text = profiles.FindIndex(p => p.Id == "text");
        var insertAt = text >= 0 ? text + 1 : profiles.FindIndex(p => p.IsFallback);
        insertAt = insertAt < 0 ? profiles.Count : insertAt;
        foreach (var profile in BuiltInData.ProfilesSchema58().Where(p => p.Id is "ebooks" or "video" or "audio" or "vector" or "archives" or "cad" or "fonts")
                     .Where(p => profiles.All(existing => existing.Id != p.Id)))
        {
            // Only the extensions no donut of the user takes yet.
            profile.Extensions = profile.Extensions.Where(claimed.Add).ToList();
            if (profile.Extensions.Count == 0)
                continue;
            profile.PresetIds = profile.PresetIds.Where(presetIds.Contains).ToList();
            profiles.Insert(insertAt++, profile);
            changed = true;
        }

        changed |= Offer(presets, profiles, "pdf", "to-docx", "to-jpg");
        changed |= Offer(presets, profiles, profiles.FirstOrDefault(p => p.IsFallback)?.Id ?? "mixed", "zip-all", "merge-pdf");
        return changed;
    }

    /// <summary>Presets that settings schema 7 puts on the built-in donuts: (donut, preset, after which preset).</summary>
    private static readonly (string Profile, string Preset, string After)[] Version7Offers =
    [
        ("pdf", "to-md", "to-txt"), ("pdf", "to-epub", "to-md"), ("office", "to-png", "to-epub"),
    ];

    /// <summary>
    /// Puts a preset on a donut after <paramref name="after"/> (or at the end), unless the donut is missing, full or
    /// has it already. Returns true when it was added.
    /// </summary>
    private static bool Offer(List<Preset> presets, List<ToolbarProfile> profiles, string profileId, string presetId, string? after)
    {
        if (profiles.FirstOrDefault(p => p.Id == profileId) is not { } profile
            || profile.PresetIds.Contains(presetId) || profile.PresetIds.Count >= ToolbarProfile.MaxSlices
            || presets.All(p => p.Id != presetId))
            return false;
        var index = after is null ? -1 : profile.PresetIds.IndexOf(after);
        profile.PresetIds.Insert(index < 0 ? profile.PresetIds.Count : index + 1, presetId);
        return true;
    }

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
