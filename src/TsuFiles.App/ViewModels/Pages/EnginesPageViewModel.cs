// Conversion tools: the two optional downloads (LibreOffice, Tesseract). Which engine converts what is fixed
// (EngineRegistry), so there is no order to choose.

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TsuFiles.App.Services;
using TsuFiles.Core.Conversion;
using TsuFiles.Core.Settings;
using TsuFiles.Engines.Infrastructure;

namespace TsuFiles.App.ViewModels.Pages;

public sealed partial class EnginesPageViewModel : ObservableObject
{
    private readonly UserDataStore _store;
    private readonly ConverterCatalog _catalog;
    private readonly EngineDownloadService _downloads;

    public EnginesPageViewModel(UserDataStore store, ConverterCatalog catalog, EngineDownloadService downloads)
    {
        _store = store;
        _catalog = catalog;
        _downloads = downloads;
        _libreOfficeForDocuments = store.Settings.LibreOfficeForDocuments;
        _libreOfficeForSheets = store.Settings.LibreOfficeForSheets;
    }

    /// <summary>Word documents → PDF through LibreOffice instead of the built-in route (App.ApplySettings re-checks the engines).</summary>
    [ObservableProperty] private bool _libreOfficeForDocuments;

    /// <summary>Spreadsheets → PDF through LibreOffice instead of the built-in route.</summary>
    [ObservableProperty] private bool _libreOfficeForSheets;

    partial void OnLibreOfficeForDocumentsChanged(bool value)
    {
        _store.Settings.LibreOfficeForDocuments = value;
        _store.SaveSettings();
    }

    partial void OnLibreOfficeForSheetsChanged(bool value)
    {
        _store.Settings.LibreOfficeForSheets = value;
        _store.SaveSettings();
    }

    /// <summary>Optional engines that are downloaded on demand.</summary>
    public IReadOnlyList<EnginePackageState> Packages => _downloads.Packages;

    // Any number of rows can be clicked; the service queues them and installs one at a time (#819).
    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task Install(EnginePackageState package) => _downloads.InstallAsync(package);

    [RelayCommand]
    private void Cancel(EnginePackageState package) => _downloads.Cancel(package);

    /// <summary>Removes a package (after the view asked for confirmation): null when it's gone, else the key of the reason (see <see cref="EngineDownloadService.Uninstall"/>).</summary>
    public string? Remove(EnginePackageState package) => _downloads.Uninstall(package);

    /// <summary>
    /// Uses the user's own copy of a package from <paramref name="path"/> (a program they picked). Returns false when
    /// that folder doesn't have the package's programs; nothing is saved then.
    /// </summary>
    public bool UseOwnCopy(EnginePackageState package, string path)
    {
        if (EngineEnvironment.FolderWithPrograms(package.Package.Id, path) is null)
            return false;
        _store.Settings.EngineOwnCopies[package.Package.Id] = path;
        _store.SaveSettings(); // App.ApplySettings re-checks the engines
        return true;
    }

    /// <summary>Goes back to TsuFiles's download (or no engine) for <paramref name="package"/>.</summary>
    public void StopUsingOwnCopy(EnginePackageState package)
    {
        if (_store.Settings.EngineOwnCopies.Remove(package.Package.Id))
            _store.SaveSettings();
    }

    /// <summary>The check can be over in a blink; the arrow on "Check again" keeps turning for at least this long so it reads as checking.</summary>
    private static readonly TimeSpan MinimumRecheckTime = TimeSpan.FromMilliseconds(900);

    [RelayCommand]
    private async Task Recheck()
    {
        // With "Reduce animations" on there is no arrow turning, so there is nothing to hold the result back for.
        var minimumSpin = Task.Delay(Motion.Enabled ? MinimumRecheckTime : TimeSpan.Zero);
        EngineEnvironment.ForgetSystemCopies(); // a tool installed meanwhile is found
        _downloads.RefreshStatus();
        _catalog.Refresh();
        _ = _catalog.CheckInBackgroundAsync();
        await minimumSpin;
    }
}
