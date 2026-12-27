// Watch folders page: folders whose new files are converted automatically (WatchFolderService). Every change is
// saved at once; the service applies it after a short pause.

using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TsuFiles.App.Controls;
using TsuFiles.App.Services;
using TsuFiles.Core.Formats;
using TsuFiles.Core.History;
using TsuFiles.Core.Localization;
using TsuFiles.Core.Presets;
using TsuFiles.Core.Settings;
using TsuFiles.Core.Watching;

namespace TsuFiles.App.ViewModels.Pages;

public sealed partial class WatchFoldersPageViewModel : ObservableObject, IDisposable
{
    private readonly UserDataStore _store;
    private readonly WatchFolderService _service;
    private readonly ILocalizer _loc;
    private readonly ConversionService? _conversions;

    public WatchFoldersPageViewModel(UserDataStore store, WatchFolderService service, ILocalizer loc, ConversionService? conversions = null)
    {
        _store = store;
        _service = service;
        _loc = loc;
        _conversions = conversions;
        Presets = store.Presets.Where(p => !p.IsGroup && !p.IsTool).Select(p => new Choice<string>(p.Id, loc.DisplayName(p), FormatLabels.NameOf(loc, p.TargetFormat))).ToList();
        OriginalsChoices =
        [
            new Choice<AfterConversion>(AfterConversion.Keep, loc["watch.originals_keep"]),
            new Choice<AfterConversion>(AfterConversion.MoveToOriginals, loc["watch.originals_move"]),
        ];
        foreach (var rule in store.Settings.WatchFolders)
            Rules.Add(new WatchRuleViewModel(rule, this));
        service.StatusChanged += OnStatusChanged;
        store.HistoryChanged += OnHistoryChanged;
    }

    public ObservableCollection<WatchRuleViewModel> Rules { get; } = [];
    public IReadOnlyList<Choice<string>> Presets { get; }
    public IReadOnlyList<Choice<AfterConversion>> OriginalsChoices { get; }
    public bool IsEmpty => Rules.Count == 0;

    [RelayCommand]
    private void Add()
    {
        var rule = new WatchRule { PresetId = Presets.FirstOrDefault(p => p.Value == "to-pdf")?.Value ?? Presets.FirstOrDefault()?.Value ?? "" };
        _store.Settings.WatchFolders.Add(rule);
        Rules.Add(new WatchRuleViewModel(rule, this));
        OnPropertyChanged(nameof(IsEmpty));
        Save();
    }

    internal void Remove(WatchRuleViewModel item)
    {
        _store.Settings.WatchFolders.Remove(item.Rule);
        Rules.Remove(item);
        OnPropertyChanged(nameof(IsEmpty));
        Save();
    }

    internal void Save() => _store.SaveSettings();

    internal string StatusOf(WatchRule rule) =>
        !rule.Enabled ? _loc["watch.status_off"]
        : string.IsNullOrWhiteSpace(rule.Folder) ? _loc["watch.status_no_folder"]
        : _store.FindConversion(rule.PresetId) is null ? _loc["watch.status_no_preset"]
        : _service.ErrorOf(rule.Id) is { } error ? _loc.Format("watch.status_error", error)
        : _service.IsWatching(rule.Id) ? _loc["watch.status_watching"]
        : _loc["watch.status_starting"];

    /// <summary>
    /// A converted file as this rule would save it, e.g. <c>scan.jpg → converted\scan.pdf</c> (a file already in the
    /// folder when there is one), and below it what happens when the name is taken and to the original. Null when the
    /// rule has no preset.
    /// </summary>
    internal (string Example, string Details)? PreviewOf(WatchRule rule)
    {
        if (_store.FindConversion(rule.PresetId) is not { } preset)
            return null;
        var folder = rule.Folder.Trim();
        var source = SampleFile(rule) ?? Path.Combine(folder, _loc["watch.sample_file"]);
        var extension = TargetExtension(preset, source);
        var applied = rule.Apply(preset);
        var output = OutputPathResolver.Resolve(applied.Output,
            new OutputPathResolver.Tokens(source, _loc.DisplayName(preset), 1, DateTime.Now), extension, _ => false) ?? "";
        var shown = folder.Length > 0 && output.StartsWith(Path.TrimEndingDirectorySeparator(folder) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            ? Path.GetRelativePath(folder, output)
            : output;
        var details = $"{_loc["presets.conflict"]}: {_loc[$"presets.conflict.{preset.Output.Conflict}"]} · "
            + _loc[rule.Originals == AfterConversion.MoveToOriginals ? "watch.preview_move" : "watch.preview_keep"];
        return ($"{Path.GetFileName(source)} → {shown}", details);
    }

    internal string Format(string key, params object[] args) => _loc.Format(key, args);

    internal string Text(string key) => _loc[key];

    internal ILocalizer Localizer => _loc;

    private static string TargetExtension(Preset preset, string source) => preset.TargetFormat switch
    {
        BuiltInData.SameAsSource => FormatRegistry.ExtensionOf(source),
        FormatRegistry.Folder => "",
        var id => FormatRegistry.FindById(id)?.PrimaryExtension ?? id,
    };

    /// <summary>A file in the folder this rule would convert, for the preview; null when there is none (yet).</summary>
    private static string? SampleFile(WatchRule rule)
    {
        if (string.IsNullOrWhiteSpace(rule.Folder) || !Directory.Exists(rule.Folder))
            return null;
        try
        {
            return Directory.EnumerateFiles(rule.Folder).Take(200).FirstOrDefault(path => !FolderWatcher.ShouldIgnore(path, rule));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private void OnStatusChanged(object? sender, EventArgs e)
    {
        foreach (var rule in Rules)
            rule.RefreshStatus();
    }

    /// <summary>A conversion finished (a watch folder's, perhaps): the cards' recent results follow.</summary>
    private void OnHistoryChanged(object? sender, EventArgs e) => Dispatcher.UIThread.Post(() =>
    {
        foreach (var rule in Rules)
            rule.RefreshResults();
    });

    /// <summary>What the rule's folder converted lately, from the history.</summary>
    internal WatchResults ResultsOf(WatchRule rule) => WatchResults.Of(_store.History, rule.Id);

    /// <summary>Converts the folder's failed files again, each with the preset its job ran with.</summary>
    internal void RetryFailures(WatchRule rule, IEnumerable<WatchFailure> failures)
    {
        if (_conversions is null)
            return;
        foreach (var group in failures.Where(f => f.Preset is not null).GroupBy(f => f.Preset!))
            _conversions.Retry(group.Select(f => f.Failure.Source), group.Key, rule.Id);
    }

    public void Dispose()
    {
        _service.StatusChanged -= OnStatusChanged;
        _store.HistoryChanged -= OnHistoryChanged;
    }
}

/// <summary>One watch folder on the page; edits go straight into the settings' <see cref="WatchRule"/>.</summary>
public sealed partial class WatchRuleViewModel : ObservableObject
{
    private readonly WatchFoldersPageViewModel _page;

    public WatchRuleViewModel(WatchRule rule, WatchFoldersPageViewModel page)
    {
        Rule = rule;
        _page = page;
        _enabled = rule.Enabled;
        _folder = rule.Folder;
        _preset = page.Presets.FirstOrDefault(p => p.Value == rule.PresetId);
        _includeSubfolders = rule.IncludeSubfolders;
        _outputFolder = rule.OutputFolder;
        _originals = page.OriginalsChoices.First(c => c.Value == rule.Originals);
        _status = page.StatusOf(rule);
        RefreshPreview();
        RefreshResults();
    }

    public WatchRule Rule { get; }
    public IReadOnlyList<Choice<string>> Presets => _page.Presets;
    public IReadOnlyList<Choice<AfterConversion>> OriginalsChoices => _page.OriginalsChoices;

    [ObservableProperty] private bool _enabled;
    [ObservableProperty] private string _folder;
    [ObservableProperty] private Choice<string>? _preset;
    [ObservableProperty] private bool _includeSubfolders;
    [ObservableProperty] private string _outputFolder;
    [ObservableProperty] private Choice<AfterConversion> _originals;
    [ObservableProperty] private string _status;

    // Optional settings ("More options"): empty means every file, named as the preset says.

    /// <summary>"scan.jpg → converted\scan.pdf": a converted file as it would be saved.</summary>
    [ObservableProperty] private string? _previewExample;

    /// <summary>What happens when the name is taken, and to the original.</summary>
    [ObservableProperty] private string? _previewDetails;

    public bool HasPreview => PreviewExample is not null;

    // Recent results of the folder, from the history.
    private WatchResults _results = new(0, []);

    /// <summary>File filter and names an earlier version set (ADR-0014 took their editor away); null when there are none.</summary>
    [ObservableProperty] private string? _oldOptions;

    public bool HasOldOptions => OldOptions is not null;

    /// <summary>Every file again, named as usual.</summary>
    [RelayCommand]
    private void ClearOldOptions() => Change(r =>
    {
        r.Include = [];
        r.FileNamePattern = "";
        r.Renames = [];
    });

    /// <summary>"12 converted · 2 failed", or null before the folder converted anything.</summary>
    [ObservableProperty] private string? _resultsSummary;

    /// <summary>The files whose last conversion failed, and why.</summary>
    [ObservableProperty] private IReadOnlyList<FailureItem> _resultFailures = [];

    [ObservableProperty] private bool _showResultFailures;

    public bool HasResults => ResultsSummary is not null;
    public bool HasResultFailures => ResultFailures.Count > 0;

    /// <summary>"2 failed": the button that shows the list.</summary>
    public string ResultFailuresLabel => _page.Format("home.failed_files", ResultFailures.Count);

    /// <summary>A failed file is still there and its preset is known and still offered.</summary>
    public bool CanRetryResults => _results.Failures.Any(f => f.Preset is { } used && BuiltInData.Offers(used) && ConversionService.Exists(f.Failure.Source));

    [RelayCommand]
    private void ToggleResultFailures() => ShowResultFailures = !ShowResultFailures;

    [RelayCommand]
    private void RetryResults() => _page.RetryFailures(Rule, _results.Failures);

    internal void RefreshResults()
    {
        _results = _page.ResultsOf(Rule);
        ResultsSummary = _results.IsEmpty ? null
            : _results.Failures.Count == 0 ? _page.Format("watch.results_ok", _results.Converted)
            : _page.Format("watch.results_failed", _results.Converted, _results.Failures.Count);
        ResultFailures = _results.Failures
            .Select(f => new FailureItem(Path.GetFileName(f.Failure.Source), FailureText.Reason(_page.Localizer, f.Failure.ErrorKey, f.Failure.ErrorDetail)))
            .ToList();
        OnPropertyChanged(nameof(HasResults));
        OnPropertyChanged(nameof(HasResultFailures));
        OnPropertyChanged(nameof(ResultFailuresLabel));
        OnPropertyChanged(nameof(CanRetryResults));
    }

    partial void OnEnabledChanged(bool value) => Change(r => r.Enabled = value);
    partial void OnFolderChanged(string value) => Change(r => r.Folder = value.Trim());
    // Null only while no preset was found for the rule (deleted); the combo box clearing itself doesn't forget the preset.
    partial void OnPresetChanged(Choice<string>? oldValue, Choice<string>? newValue)
    {
        if (!Choices.Restore(oldValue, newValue, v => Preset = v))
            Change(r => r.PresetId = newValue?.Value ?? "");
    }
    partial void OnIncludeSubfoldersChanged(bool value) => Change(r => r.IncludeSubfolders = value);
    partial void OnOutputFolderChanged(string value) => Change(r => r.OutputFolder = value.Trim());
    partial void OnOriginalsChanged(Choice<AfterConversion>? oldValue, Choice<AfterConversion> newValue)
    {
        if (!Choices.Restore(oldValue, newValue, v => Originals = v))
            Change(r => r.Originals = newValue.Value);
    }

    [RelayCommand]
    private void Remove() => _page.Remove(this);

    internal void RefreshStatus() => Status = _page.StatusOf(Rule);

    private void Change(Action<WatchRule> change)
    {
        change(Rule);
        _page.Save();
        RefreshStatus();
        RefreshPreview();
    }

    private void RefreshPreview()
    {
        List<string> old = [.. Rule.Include];
        if (Rule.FileNamePattern.Length > 0)
            old.Add(Rule.FileNamePattern);
        old.AddRange(Rule.Renames.Where(r => !r.IsBlank).Select(r => $"{r.Find} → {r.Replace}"));
        OldOptions = old.Count == 0 ? null : _page.Format("watch.old_options", string.Join("; ", old));
        OnPropertyChanged(nameof(HasOldOptions));
        var preview = _page.PreviewOf(Rule);
        PreviewExample = preview?.Example;
        PreviewDetails = preview?.Details;
        OnPropertyChanged(nameof(HasPreview));
    }
}

