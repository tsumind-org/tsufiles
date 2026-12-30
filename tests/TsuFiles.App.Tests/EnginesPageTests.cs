// The conversion tools page: installing, and the LibreOffice switches that open from its card.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.Logging.Abstractions;
using TsuFiles.App.Services;
using TsuFiles.App.ViewModels;
using TsuFiles.App.ViewModels.Pages;
using TsuFiles.App.Views;
using TsuFiles.App.Views.Pages;
using TsuFiles.Core.Conversion;
using TsuFiles.Core.Localization;
using TsuFiles.Core.Settings;
using TsuFiles.Engines.Infrastructure;

namespace TsuFiles.App.Tests;

public class EnginesPageTests
{
    private static void Pump()
    {
        for (var i = 0; i < 40; i++)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }
    }

    [AvaloniaFact]
    public void A_package_Windows_Installer_cannot_open_says_why_in_the_users_language()
    {
        // #527: msiexec 1620, a junction on the way. The card says so in the user's language, with the log's path.
        TestServices.EnsureInitialized("en");
        var loc = AppHost.Get<LocalizationService>();
        var failure = TsuFiles.Engines.Infrastructure.EngineInstaller.MsiFailure("libreoffice", 1620, @"C:\Temp\tsufiles-msiexec.log");
        try
        {
            loc.SetLanguage("vi");
            var text = EngineDownloadService.ErrorText(loc, failure);
            Assert.StartsWith(loc["error.msi_link"], text);
            Assert.NotEqual("error.msi_link", loc["error.msi_link"]);
            Assert.EndsWith(@"(msiexec 1620, log: C:\Temp\tsufiles-msiexec.log)", text);
            Assert.Equal(loc["error.msi_busy"], EngineDownloadService.ErrorText(loc, TsuFiles.Engines.Infrastructure.EngineInstaller.MsiFailure("libreoffice", 1618, "log")));
        }
        finally
        {
            loc.SetLanguage("en");
        }
        Assert.Contains("exit code 1603", EngineDownloadService.ErrorText(loc, new AggregateException(
            TsuFiles.Engines.Infrastructure.EngineInstaller.MsiFailure("libreoffice", 1603, "log"))));
    }

    [AvaloniaFact]
    public void Another_TsuFiles_installing_the_package_is_said_in_the_users_language()
    {
        // #963: the card showed EngineBusyException's English message.
        TestServices.EnsureInitialized("en");
        var loc = AppHost.Get<LocalizationService>();
        try
        {
            loc.SetLanguage("vi");
            var text = EngineDownloadService.ErrorText(loc, new TsuFiles.Engines.Infrastructure.EngineBusyException("libreoffice"));
            Assert.Equal(loc["error.engine_busy"], text);
            Assert.NotEqual("error.engine_busy", text);
            Assert.DoesNotContain("being installed by another TsuFiles", text);
        }
        finally
        {
            loc.SetLanguage("en");
        }
    }

    [AvaloniaFact]
    public void Only_LibreOffice_has_settings_and_they_change_the_saved_switches()
    {
        TestServices.EnsureInitialized("en");
        var store = AppHost.Get<UserDataStore>();
        var before = store.Settings.LibreOfficeForSheets;
        var vm = new EnginesPageViewModel(store, AppHost.Get<TsuFiles.Core.Conversion.ConverterCatalog>(),
            AppHost.Get<EngineDownloadService>());
        try
        {
            Assert.Equal(["libreoffice", "tesseract"], vm.Packages.Select(p => p.Package.Id).Order(StringComparer.Ordinal));
            Assert.Equal(["libreoffice"], vm.Packages.Where(p => p.HasSettings).Select(p => p.Package.Id));

            var options = new LibreOfficeOptionsWindow { DataContext = vm };
            options.Show();
            Pump();
            var sheets = options.GetVisualDescendants().OfType<ToggleSwitch>().ElementAt(1);
            sheets.IsChecked = !before;
            Assert.Equal(!before, store.Settings.LibreOfficeForSheets);
            options.Close();
        }
        finally
        {
            vm.LibreOfficeForSheets = before;
        }
    }

    [AvaloniaFact]
    public void A_second_engine_can_be_installed_while_one_downloads_and_waits_its_turn()
    {
        // #819: one install running must not turn off the Install button on the other cards.
        TestServices.EnsureInitialized("en");
        var downloads = new EngineDownloadService(AppHost.Get<ConverterCatalog>(), AppHost.Get<ILocalizer>(), NullLogger<EngineDownloadService>.Instance);
        var started = new List<string>();
        downloads.InstallPackage = (package, _, token) =>
        {
            Dispatcher.UIThread.Post(() => started.Add(package.Id));
            return Task.Delay(Timeout.Infinite, token);
        };
        var vm = new EnginesPageViewModel(AppHost.Get<UserDataStore>(), AppHost.Get<ConverterCatalog>(), downloads);
        var (first, second) = (downloads.Packages.Where(p => p.CanInstall).ElementAt(0), downloads.Packages.Where(p => p.CanInstall).ElementAt(1));
        try
        {
            vm.InstallCommand.Execute(first);
            for (var i = 0; i < 200 && started.Count == 0; i++)
            {
                Thread.Sleep(10);
                Pump();
            }
            Assert.Equal([first.Package.Id], started);
            Assert.True(first.IsBusy);

            Assert.True(vm.InstallCommand.CanExecute(second));
            vm.InstallCommand.Execute(second);
            Pump();
            Assert.Equal(EnginePackageStatus.Queued, second.Status);
            Assert.Equal([first.Package.Id], started); // waits for the first one

            // Cancel on the first card stops only the first; the second then gets its turn.
            vm.CancelCommand.Execute(first);
            for (var i = 0; i < 200 && started.Count < 2; i++)
            {
                Thread.Sleep(10);
                Pump();
            }
            Assert.False(first.IsBusy);
            Assert.True(second.IsBusy);
            Assert.Equal([first.Package.Id, second.Package.Id], started);
        }
        finally
        {
            downloads.Cancel(first);
            downloads.Cancel(second);
            Pump();
        }
    }
}
