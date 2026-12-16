using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using TsuFiles.App.Services;
using TsuFiles.App.ViewModels.Pages;
using TsuFiles.Core;
using TsuFiles.Core.Localization;

namespace TsuFiles.App.Views.Pages;

public partial class GeneralPage : UserControl
{
    private static readonly FilePickerFileType JsonType = new("TsuFiles presets") { Patterns = ["*.json"] };

    internal static readonly Uri WhySignInUrl = new(ForkDefaults.HomepageUrl + "/privacy#dang-nhap");

    public GeneralPage() => InitializeComponent();

    private GeneralPageViewModel? Vm => DataContext as GeneralPageViewModel;

    private async void OnWhySignIn(object? sender, RoutedEventArgs e) =>
        await ExternalLinks.OpenAsync(WhySignInUrl.AbsoluteUri, ExternalLinks.Privacy, sender as Control);

    // TsuFiles (REL1 R2d): modal "Mời tác giả ly cà phê" (PRODUCT_POLICY 3.7); chỉ ở đây và trang Giới thiệu.
    private async void OnSupport(object? sender, RoutedEventArgs e)
    {
        if (sender is Control origin)
            await SupportWindow.ShowFromAsync(origin);
    }

    private async void OnExport(object? sender, RoutedEventArgs e)
    {
        if (Vm is null || TopLevel.GetTopLevel(this) is not { } top)
            return;
        var file = await top.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = "tsufiles-presets.json",
            DefaultExtension = "json",
            FileTypeChoices = [JsonType],
        });
        if (file?.TryGetLocalPath() is { } path)
            Vm.Export(path);
    }

    private async void OnBrowseDefaultFolder(object? sender, RoutedEventArgs e)
    {
        if (Vm is null || TopLevel.GetTopLevel(this) is not { } top)
            return;
        var folders = await top.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { AllowMultiple = false });
        if (folders.FirstOrDefault()?.TryGetLocalPath() is { } path)
            Vm.DefaultFolder = path;
    }

    private async void OnBrowseBrowserFolder(object? sender, RoutedEventArgs e)
    {
        if (Vm is null || TopLevel.GetTopLevel(this) is not { } top)
            return;
        var start = await top.StorageProvider.TryGetFolderFromPathAsync(Vm.BrowserFolderInUse);
        var folders = await top.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { AllowMultiple = false, SuggestedStartLocation = start });
        if (folders.FirstOrDefault()?.TryGetLocalPath() is { } path)
            Vm.BrowserFolder = path;
    }

    private async void OnImport(object? sender, RoutedEventArgs e)
    {
        if (Vm is null || TopLevel.GetTopLevel(this) is not { } top)
            return;
        var files = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { FileTypeFilter = [JsonType] });
        if (files.FirstOrDefault()?.TryGetLocalPath() is { } path)
            Vm.Import(path);
    }

    private async void OnReset(object? sender, RoutedEventArgs e)
    {
        if (Vm is null || TopLevel.GetTopLevel(this) is not Window owner)
            return;
        var loc = AppHost.Get<ILocalizer>();
        if (await AppHost.Get<WindowService>().ConfirmAsync(owner, loc["general.reset_confirm"]))
            Vm.ResetLibrary();
    }
}
