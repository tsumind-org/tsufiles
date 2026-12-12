// The Engines page: dragging a card changes the engine priority, the LibreOffice switches open from its card.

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

    private static Point Middle(Control card, Visual to) => card.TranslatePoint(new Point(card.Bounds.Width / 2, card.Bounds.Height / 2), to)!.Value;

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
    public void Dragging_a_card_below_the_next_one_moves_it_there_and_saves_the_order()
    {
        TestServices.EnsureInitialized("en");
        var store = AppHost.Get<UserDataStore>();
        var saved = store.Settings.EnginePriority.ToList();
        var vm = new MainWindowViewModel(AppHost.Services, AppHost.Get<ILocalizer>(), AppHost.Get<UpdateService>(), AppHost.Get<UserDataStore>());
        vm.Navigate("engines");
        var window = new MainWindow { DataContext = vm, Width = 1080, Height = 820 };
        window.Show();
        Pump();
        try
        {
            var page = window.GetVisualDescendants().OfType<EnginesPage>().Single();
            var engines = ((EnginesPageViewModel)page.DataContext!).Engines;
            var (first, second, third) = (engines[0], engines[1], engines[2]);
            var list = page.FindControl<ItemsControl>("EngineList")!;
            // The first card a little below the top of the page, away from the edges that scroll the page while dragging.
            var scroller = page.FindAncestorOfType<ScrollViewer>()!;
            var top = list.ContainerFromIndex(0)!.TranslatePoint(default, scroller)!.Value.Y;
            scroller.Offset = scroller.Offset.WithY(scroller.Offset.Y + top - 150);
            Pump();

            // Only the handle has a cursor of its own: not the card, and not its arrow buttons.
            var firstCard = list.ContainerFromIndex(0)!;
            Assert.Null(firstCard.GetVisualDescendants().OfType<Border>().First(b => b.Classes.Contains("engine")).Cursor);
            Assert.All(firstCard.GetVisualDescendants().OfType<Button>().Where(b => b.Classes.Contains("icon")), b => Assert.Null(b.Cursor));
            Assert.Null(list.Cursor);

            // Grab the first card and move past the middle of the second one: it moves there while dragging.
            var from = Middle(list.ContainerFromIndex(0)!, window);
            var past = Middle(list.ContainerFromIndex(1)!, window) + new Point(0, 12);
            window.MouseDown(from, MouseButton.Left);
            window.MouseMove(from + new Point(0, 8));
            Assert.True(first.IsDragging);
            Assert.NotNull(list.Cursor); // the move cursor stays for the whole drag, even outside the list
            window.MouseMove(past);
            Pump();
            Assert.Equal([second, first, third], engines.Take(3));
            Assert.Equal(saved, store.Settings.EnginePriority); // saved on release

            window.MouseUp(past, MouseButton.Left);
            Pump();
            Assert.False(first.IsDragging);
            Assert.Null(list.Cursor);
            Assert.Equal(engines.Select(e => e.Converter.Id), store.Settings.EnginePriority);

            // A click without moving changes nothing.
            var order = engines.ToList();
            var at = Middle(list.ContainerFromIndex(2)!, window);
            window.MouseDown(at, MouseButton.Left);
            window.MouseUp(at, MouseButton.Left);
            Pump();
            Assert.Equal(order, engines);
        }
        finally
        {
            window.Close();
            store.Settings.EnginePriority = saved;
            store.SaveSettings();
        }
    }

    [AvaloniaFact]
    public void Only_LibreOffice_has_settings_and_they_change_the_saved_switches()
    {
        TestServices.EnsureInitialized("en");
        var store = AppHost.Get<UserDataStore>();
        var before = store.Settings.LibreOfficeForSheets;
        var vm = new EnginesPageViewModel(store, AppHost.Get<TsuFiles.Core.Conversion.ConverterCatalog>(), AppHost.Get<ILocalizer>(),
            AppHost.Get<EngineDownloadService>());
        try
        {
            Assert.Equal(["libreoffice"], vm.Packages.Where(p => p.HasSettings).Select(p => p.Package.Id));

            var options = new LibreOfficeOptionsWindow { DataContext = vm };
            options.Show();
            Pump();
            var sheets = options.GetVisualDescendants().OfType<ToggleSwitch>().ElementAt(2);
            sheets.IsChecked = !before;
            Assert.Equal(!before, store.Settings.LibreOfficeForSheets);
            options.Close();
        }
        finally
        {
            vm.LibreOfficeForSheets = before;
            vm.Dispose();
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
        var vm = new EnginesPageViewModel(AppHost.Get<UserDataStore>(), AppHost.Get<ConverterCatalog>(), AppHost.Get<ILocalizer>(), downloads);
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
            vm.Dispose();
        }
    }
}
