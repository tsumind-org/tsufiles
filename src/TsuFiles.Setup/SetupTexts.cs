// Setup's texts: the app's own translation files (src/TsuFiles.App/Assets/i18n, embedded), so Setup speaks Vietnamese in the
// app's words (ADR-0021; English is the fallback of missing strings). Setup's own keys start with "installer."; it also uses the app's names of the options
// and engines. Published as resources, so XAML binds them with DynamicResource like the app does.

using System.Globalization;
using System.Text.Json;
using Avalonia.Controls;

namespace TsuFiles.Setup;

public sealed class SetupTexts
{
    private readonly Dictionary<string, string> _english = Load("en");
    private Dictionary<string, string> _current;

    public SetupTexts(string language)
    {
        _current = _english;
        SetLanguage(language);
    }

    /// <summary>TsuFiles's languages (the app's list, AppLanguages) whose translation file Setup carries: all of them.</summary>
    public static IReadOnlyList<(string Code, string NativeName)> Languages { get; } =
        TsuFiles.App.Services.AppLanguages.All
            .Where(l => typeof(SetupTexts).Assembly.GetManifestResourceInfo($"i18n.{l.Code}.json") is not null).ToList();

    public string Language { get; private set; } = "en";

    public event EventHandler? LanguageChanged;

    public string this[string key] =>
        _current.TryGetValue(key, out var value) ? value
        : _english.TryGetValue(key, out var fallback) ? fallback
        : key;

    public string Format(string key, params object[] args)
    {
        try
        {
            return string.Format(CultureInfo.InvariantCulture, this[key], args);
        }
        catch (FormatException)
        {
            return this[key];
        }
    }

    public void SetLanguage(string language)
    {
        Language = Resolve(language);
        _current = Language == "en" ? _english : Load(Language);
        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Publishes every text into <paramref name="resources"/> (English for missing translations).</summary>
    public void Publish(IResourceDictionary resources)
    {
        var entries = _english.Keys.Concat(_current.Keys).Distinct()
            .Select(key => new KeyValuePair<object, object?>(key, this[key]));
        // ResourceDictionary batches notifications; retain support for other IResourceDictionary implementations.
        if (resources is ResourceDictionary dictionary)
            dictionary.SetItems(entries);
        else
            foreach (var (key, value) in entries)
                resources[key] = value;
    }

    /// <summary>
    /// A language code for <paramref name="setting"/>: an explicit shipped code ("vi", "VI", "en"), anything else
    /// ("auto", /LANG=ko of an older script, nothing) Vietnamese - Windows' display language is not asked (ADR-0021).
    /// </summary>
    public static string Resolve(string? setting) =>
        Languages.FirstOrDefault(l => l.Code.Equals(setting, StringComparison.OrdinalIgnoreCase)).Code
        ?? TsuFiles.App.Services.AppLanguages.Default;

    internal static Dictionary<string, string> Load(string code)
    {
        using var stream = typeof(SetupTexts).Assembly.GetManifestResourceStream($"i18n.{code}.json");
        if (stream is null)
            return [];
        using var json = JsonDocument.Parse(stream);
        return json.RootElement.EnumerateObject()
            .Where(p => p.Value.ValueKind == JsonValueKind.String)
            // TsuFiles: đổi tên hiển thị "TsuFiles" -> "TsuFiles" (xem ForkDefaults.Brand).
            .ToDictionary(p => p.Name, p => TsuFiles.Core.ForkDefaults.Brand(p.Value.GetString() ?? ""));
    }
}
