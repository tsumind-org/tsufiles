using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using TsuFiles.App.ViewModels.Pages;

namespace TsuFiles.App.Views.Pages;

public partial class GeneralPage : UserControl
{
    public GeneralPage() => InitializeComponent();

    private GeneralPageViewModel? Vm => DataContext as GeneralPageViewModel;

    private async void OnBrowseDefaultFolder(object? sender, RoutedEventArgs e)
    {
        if (Vm is null || TopLevel.GetTopLevel(this) is not { } top)
            return;
        var folders = await top.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { AllowMultiple = false });
        if (folders.FirstOrDefault()?.TryGetLocalPath() is { } path)
            Vm.DefaultFolder = path;
    }
}
