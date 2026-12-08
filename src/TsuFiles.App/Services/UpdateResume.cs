// Phase CN2c-2 (APP_INTEGRITY.md 2.7 bước 4): what was on screen when the user pressed Update, so the new version opens
// there again. Written just before the installer runs; read once (and deleted) when the installer starts the new version
// with --whats-new. Small, local, never sent anywhere.

using System.Text.Json;
using System.Text.RegularExpressions;

namespace TsuFiles.App.Services;

/// <param name="Page">The main window's page (<c>NavItem.Key</c>), or null.</param>
/// <param name="WindowShown">The main window was open (not in the tray).</param>
public sealed partial record UpdateResume(string? Page, bool WindowShown)
{
    public const string FileName = "update-resume.json";

    /// <summary>An older file belongs to an update that did not finish (or to another run): it is ignored.</summary>
    internal static readonly TimeSpan MaxAge = TimeSpan.FromMinutes(30);

    /// <summary>Clock differences between the old and the new process are tiny; a file far in the future is not trusted.</summary>
    private static readonly TimeSpan Skew = TimeSpan.FromMinutes(1);

    public static void Save(string directory, UpdateResume state, DateTimeOffset now)
    {
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, FileName);
        var temporary = path + ".tmp";
        using (var stream = File.Create(temporary))
        using (var json = new Utf8JsonWriter(stream))
        {
            json.WriteStartObject();
            json.WriteNumber("v", 1);
            if (state.Page is { } page && ValidPage(page))
                json.WriteString("page", page);
            json.WriteBoolean("shown", state.WindowShown);
            json.WriteNumber("at", now.ToUnixTimeSeconds());
            json.WriteEndObject();
        }
        File.Move(temporary, path, overwrite: true);
    }

    /// <summary>
    /// The state the last run saved, when it is recent and well-formed; null otherwise. The file is deleted either way,
    /// so it is used at most once.
    /// </summary>
    public static UpdateResume? Take(string directory, DateTimeOffset now)
    {
        var path = Path.Combine(directory, FileName);
        if (!File.Exists(path))
            return null;
        try
        {
            var info = new FileInfo(path);
            if (info.Length > 4096)
                return null;
            using var json = JsonDocument.Parse(File.ReadAllBytes(path));
            var root = json.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("v", out var v) || v.ValueKind != JsonValueKind.Number || v.GetInt32() != 1
                || !root.TryGetProperty("at", out var at) || at.ValueKind != JsonValueKind.Number
                || !root.TryGetProperty("shown", out var shown) || shown.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                return null;
            var age = now - DateTimeOffset.FromUnixTimeSeconds(at.GetInt64());
            if (age > MaxAge || age < -Skew)
                return null;
            string? page = null;
            if (root.TryGetProperty("page", out var p))
            {
                page = p.ValueKind == JsonValueKind.String ? p.GetString() : null;
                if (page is null || !ValidPage(page))
                    return null;
            }
            return new UpdateResume(page, shown.GetBoolean());
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or FormatException
                                       or InvalidOperationException or ArgumentOutOfRangeException)
        {
            return null;
        }
        finally
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    /// <summary>Page keys are short lowercase words ("home", "watch", "engines").</summary>
    internal static bool ValidPage(string page) => PageKey().IsMatch(page);

    [GeneratedRegex("^[a-z][a-z0-9_-]{0,31}$")]
    private static partial Regex PageKey();
}
