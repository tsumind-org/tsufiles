// Conversion tools page: install, remove or use your own copy of LibreOffice and Tesseract, and the LibreOffice switches.

using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using TsuFiles.App.Services;
using TsuFiles.App.ViewModels.Pages;
using TsuFiles.Core.Localization;

namespace TsuFiles.App.Views.Pages;

public partial class EnginesPage : UserControl
{
    public EnginesPage() => InitializeComponent();

    /// <summary>The LibreOffice switches, in their own window.</summary>
    private async void OnPackageSettings(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is not Window window)
            return;

        if (DataContext is EnginesPageViewModel vm)
            await new LibreOfficeOptionsWindow { DataContext = vm }.ShowDialog(window);
    }

    /// <summary>Picks the program of a copy the user already has (soffice.exe, tesseract.exe) and uses it.</summary>
    private async void OnUseOwnCopy(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: EnginePackageState package } || DataContext is not EnginesPageViewModel vm ||
            TopLevel.GetTopLevel(this) is not Window window)
            return;
        var loc = AppHost.Get<ILocalizer>();
        var programs = TsuFiles.Engines.Infrastructure.EngineEnvironment.OwnCopyPrograms[package.Package.Id];
        string? path;
        if (OperatingSystem.IsMacOS() && package.Package.Id == "libreoffice")
        {
            var folders = await window.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = loc.Format("engines.use_own_app_folder", package.Name),
                AllowMultiple = false,
            });
            path = folders.FirstOrDefault()?.TryGetLocalPath();
        }
        else
        {
            var files = await window.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = loc.Format("engines.use_own_title", package.Name),
                AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType(programs[0]) { Patterns = [programs[0]] }, FilePickerFileTypes.All],
            });
            path = files.FirstOrDefault()?.TryGetLocalPath();
        }
        if (path is null)
            return;
        if (!vm.UseOwnCopy(package, path))
            await AppHost.Get<WindowService>().MessageAsync(window, loc.Format("engines.use_own_missing", string.Join(", ", programs)));
    }

    private void OnStopOwnCopy(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: EnginePackageState package } && DataContext is EnginesPageViewModel vm)
            vm.StopUsingOwnCopy(package);
    }

    private async void OnRemove(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: EnginePackageState package } || DataContext is not EnginesPageViewModel vm ||
            TopLevel.GetTopLevel(this) is not Window window)
            return;
        var loc = AppHost.Get<ILocalizer>();
        if (!await AppHost.Get<WindowService>().ConfirmAsync(window, loc.Format("engines.remove_confirm", package.Name), destructive: true))
            return;
        if (vm.Remove(package) is { } reason)
            await AppHost.Get<WindowService>().MessageAsync(window, loc[reason]);
    }
}
