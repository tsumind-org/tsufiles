// About: version, license, third-party notices.

using Avalonia.Platform;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TsuFiles.App.Services;
using TsuFiles.Core;
using TsuFiles.Core.Localization;
using TsuFiles.Core.Settings;

namespace TsuFiles.App.ViewModels.Pages;

public sealed partial class AboutPageViewModel : ObservableObject, IDisposable
{
    private readonly ILocalizer _loc;
    private readonly UserDataStore _store;
    private readonly UpdateService _updates;
    private readonly WhatsNewService? _whatsNew;

    public AboutPageViewModel(ILocalizer loc, UserDataStore store, UpdateService updates, WhatsNewService? whatsNew = null,
        UpdateBadgeService? badge = null)
    {
        Badge = badge;
        if (badge is not null)
            badge.PropertyChanged += OnBadgeChanged;
        _loc = loc;
        _store = store;
        _updates = updates;
        _whatsNew = whatsNew;
        Version = loc.Format("about.version", UpdateService.CurrentVersion);
        VersionBadge = "v" + UpdateService.CurrentVersion;
        // VERSIONING.md 2.3: bản Filee gốc làm nền ("Dựa trên Filee 2.4.0"); tên đi qua tham số để Brand() không đổi nó.
        BasedOn = loc.Format("about.based_on", $"{ForkDefaults.UpstreamName} {ForkDefaults.UpstreamBaseVersion}");
        if (whatsNew?.Latest is { } deck)
            WhatsNewText = loc.Format("whats_new.about_link", deck.DisplayVersion);
        _checkForUpdates = store.Settings.CheckForUpdates;
        ShowUpdateState(updates.LatestVersion);
        updates.PropertyChanged += OnUpdatesChanged;
    }

    public string Version { get; }

    /// <summary>TsuFiles: huy hiệu "bản cũ" trên logo cạnh số phiên bản (APP_INTEGRITY 2.6); null trong test dựng tay.</summary>
    public UpdateBadgeService? Badge { get; }

    /// <summary>Logo cạnh tên: đã ghép huy hiệu khi chậm bản.</summary>
    public Avalonia.Media.IImage Logo => Badge?.LargeLogo ?? PlainLogo.Value;

    private static readonly Lazy<Avalonia.Media.Imaging.Bitmap> PlainLogo =
        new(() => new Avalonia.Media.Imaging.Bitmap(AssetLoader.Open(new Uri("avares://TsuFiles/Assets/Icons/tsufiles.png"))));

    private void OnBadgeChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(UpdateBadgeService.LargeLogo))
            OnPropertyChanged(nameof(Logo));
    }

    /// <summary>"Dựa trên Filee 2.4.0".</summary>
    public string BasedOn { get; }

    /// <summary>The version as shown in the pill next to the name ("v2.3.0"); the "v" is not translated.</summary>
    public string VersionBadge { get; }

    public string RepositoryUrl { get; } = UpdateService.RepositoryUrl;

    /// <summary>"What's new in TsuFiles 2.0": the slides of the newest version up to this one; null when there are none.</summary>
    public string? WhatsNewText { get; }

    public bool HasWhatsNew => WhatsNewText is not null;

    [RelayCommand]
    private void ShowWhatsNew() => _whatsNew?.Show();

    /// <summary>The page is rebuilt on every visit; the update service lives on.</summary>
    public void Dispose()
    {
        _updates.PropertyChanged -= OnUpdatesChanged;
        if (Badge is not null)
            Badge.PropertyChanged -= OnBadgeChanged;
    }

    // ── Updates: the automatic check and "Check now" ──

    [ObservableProperty] private bool _checkForUpdates;
    [ObservableProperty] private bool _updateAvailable;
    [ObservableProperty] private string _updateStatus = "";

    /// <summary>"Update" in an installed copy, "Download" in a portable one.</summary>
    public string UpdateButtonText => _loc[UpdateTexts.ButtonKey];

    partial void OnCheckForUpdatesChanged(bool value)
    {
        _store.Settings.CheckForUpdates = value;
        _store.SaveSettings();
    }

    private void OnUpdatesChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (UpdateTexts.Affects(e.PropertyName))
            ShowUpdateState(_updates.LatestVersion);
    }

    /// <summary>A check can finish in a blink; the arrow on "Check now" keeps turning for at least this long so it reads as checking.</summary>
    private static readonly TimeSpan MinimumCheckTime = TimeSpan.FromMilliseconds(900);

    [RelayCommand]
    private async Task CheckNow()
    {
        // With "Reduce animations" on there is no arrow turning, so there is nothing to hold the result back for.
        var minimumSpin = Task.Delay(Motion.Enabled ? MinimumCheckTime : TimeSpan.Zero);
        var newer = await _updates.CheckAsync();
        await minimumSpin;
        ShowUpdateState(newer, afterCheck: true);
    }

    /// <summary>Downloads and runs the new installer, which updates TsuFiles in place (a portable copy opens the download page).</summary>
    [RelayCommand]
    private Task DownloadUpdate() => AppHost.Get<WindowService>().StartUpdateAsync(_updates);

    private void ShowUpdateState(string? newer, bool afterCheck = false)
    {
        UpdateAvailable = newer is not null && !_updates.IsBusy;
        UpdateStatus = UpdateTexts.Status(_updates, _loc) is { } progress ? progress
            : newer is not null ? _loc.Format("general.update_available", newer)
            : afterCheck ? _loc.Format("general.update_none", UpdateService.CurrentVersion)
            : "";
    }

    public string Notices { get; } = ReadNotices();

    private static string ReadNotices()
    {
        var uri = new Uri("avares://TsuFiles/Assets/THIRD-PARTY-NOTICES.md");
        if (!AssetLoader.Exists(uri))
            return "";
        using var reader = new StreamReader(AssetLoader.Open(uri));
        return reader.ReadToEnd();
    }
}
