// Loads Assets/i18n/<lang>.json and exposes the strings to XAML as dynamic resources.
//
// XAML:  Text="{DynamicResource nav.home}"   (updates live when the language changes)
// Code:  _loc["nav.home"]  or  _loc.Format("home.files", 3)

using System.Globalization;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;
using TsuFiles.Core.Localization;

namespace TsuFiles.App.Services;

/// <summary>JSON based localization with live language switching.</summary>
public sealed class LocalizationService : ILocalizer
{
    /// <summary>Translation files shipped with TsuFiles: code → native name (see AppLanguages).</summary>
    public static readonly IReadOnlyList<(string Code, string NativeName)> Languages = AppLanguages.All;

    private readonly ResourceDictionary _resources = new();
    private readonly Dictionary<string, string> _english;
    private Dictionary<string, string> _current;

    public LocalizationService()
    {
        _english = LoadStrings("en");
        _current = _english;
    }

    public string Language { get; private set; } = "en";

    private bool _initialized;

    /// <summary>True if <see cref="SetLanguage"/> would change anything.</summary>
    public bool NeedsUpdate(string setting) => !_initialized || Resolve(setting) != Language;

    public event EventHandler? LanguageChanged;

    public string this[string key] =>
        _current.TryGetValue(key, out var value) ? value
        : _english.TryGetValue(key, out var fallback) ? fallback
        : key;

    public string Format(string key, params object[] args)
    {
        try
        {
            return string.Format(CultureInfo.CurrentCulture, this[key], args);
        }
        catch (FormatException)
        {
            return this[key];
        }
    }

    /// <summary>Registers the string dictionary with the application so XAML can use DynamicResource.</summary>
    public void Attach(Application app) => app.Resources.MergedDictionaries.Add(_resources);

    /// <summary>Switches the UI language (<see cref="Resolve"/>: Vietnamese unless "en" is asked for explicitly).</summary>
    public void SetLanguage(string setting)
    {
        var code = Resolve(setting);
        _current = code == "en" ? _english : LoadStrings(code);
        Language = code;

        var culture = CultureInfo.GetCultureInfo(code);
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;

        // Every key is published (English fallback for missing translations) so DynamicResource never breaks. All in
        // one SetItems: setting the keys one by one raises a resource change per key, and each reaches every control of
        // every window still alive.
        _resources.SetItems(_english.Keys.Concat(_current.Keys).Distinct()
            .Select(key => new KeyValuePair<object, object?>(key, this[key])));

        _initialized = true;
        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Left-to-right <paramref name="text"/> inside a sentence of the UI language: in Arabic a list like ".jpg, .png"
    /// keeps its dots in front (left-to-right marks around it). Unchanged in left-to-right languages.
    /// </summary>
    public static string LeftToRight(string text) =>
        CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft ? "\u200E" + text + "\u200E" : text;

    /// <summary>
    /// Maps a language code to a shipped language. TsuFiles speaks Vietnamese only (ADR-0021, phiếu HD-0018): "auto", a
    /// language no longer shipped and anything unknown are Vietnamese, the OS language is never asked. An explicit "en" is
    /// still English: the upstream translation stays as the fallback of missing strings, and the inherited tests read it.
    /// The app never asks for it (UserDataStore.Load turns every saved choice into Vietnamese).
    /// </summary>
    public static string Resolve(string setting) =>
        Languages.FirstOrDefault(l => l.Code.Equals(setting, StringComparison.OrdinalIgnoreCase)).Code ?? AppLanguages.Default;

    /// <summary>
    /// Reads a translation file. Missing files yield an empty dictionary (English is used instead).
    /// <paramref name="loader"/> reads assets before Avalonia is set up (a message shown by Program).
    /// </summary>
    internal static Dictionary<string, string> LoadStrings(string code, IAssetLoader? loader = null)
    {
        var uri = new Uri($"avares://TsuFiles/Assets/i18n/{code}.json");
        if (!(loader?.Exists(uri) ?? AssetLoader.Exists(uri)))
            return [];
        using var stream = loader?.Open(uri) ?? AssetLoader.Open(uri);
        // TsuFiles: đổi tên hiển thị "TsuFiles" -> "TsuFiles" ngay khi nạp, để không phải sửa từng tệp dịch.
        var strings = JsonSerializer.Deserialize(stream, AppJsonContext.Default.DictionaryStringString) ?? [];
        foreach (var key in strings.Keys.ToList())
            strings[key] = TsuFiles.Core.ForkDefaults.Brand(strings[key]);
        return strings;
    }

    /// <summary>
    /// One string in Vietnamese, before Avalonia (and the settings) are loaded: for the messages a launch shows when it
    /// can't reach the running TsuFiles. Falls back to English, then to the key.
    /// </summary>
    internal static string EarlyText(string key)
    {
        try
        {
            var loader = new StandardAssetLoader(typeof(LocalizationService).Assembly);
            var code = Resolve(TsuFiles.Core.ForkDefaults.DefaultLanguage);
            if (LoadStrings(code, loader).TryGetValue(key, out var text) || LoadStrings("en", loader).TryGetValue(key, out text))
                return text;
        }
        catch (Exception ex) when (ex is IOException or JsonException or InvalidOperationException or ArgumentException)
        {
        }
        return key;
    }
}
