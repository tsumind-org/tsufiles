using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using TsuFiles.App.Services;
using TsuFiles.App.ViewModels;
using TsuFiles.App.ViewModels.Pages;
using TsuFiles.App.Views;
using TsuFiles.App.Views.Pages;
using TsuFiles.Core.Localization;
using TsuFiles.Core.Settings;
using TsuFiles.Core.Watching;

namespace TsuFiles.App.Tests;

/// <summary>ADR-0014: four pages, and the choices of the ones that are gone on the Settings page.</summary>
[Collection("MainWindow")]
public class SettingsPageTests
{
    [AvaloniaFact]
    public void The_main_window_has_four_pages_and_each_opens()
    {
        TestServices.EnsureInitialized("vi");
        using var vm = new MainWindowViewModel(AppHost.Services, AppHost.Get<ILocalizer>(), AppHost.Get<UpdateService>(), AppHost.Get<UserDataStore>());
        var window = new MainWindow { DataContext = vm, Width = 1080, Height = 760 };
        window.Show();
        try
        {
            Assert.Equal(["home", "general", "engines", "about"], vm.Items.Select(i => i.Key));
            Assert.Equal(["Trang chủ", "Cài đặt", "Công cụ chuyển đổi", "Giới thiệu"], vm.Items.Select(i => i.Title));
            foreach (var item in vm.Items)
            {
                vm.SelectedItem = item;
                Dispatcher.UIThread.RunJobs();
                Assert.DoesNotContain(window.GetVisualDescendants().OfType<TextBlock>(), t => t.Text?.StartsWith("View not found", StringComparison.Ordinal) == true);
            }
            // A page an earlier version had open when it updated: the window stays where it is.
            vm.Navigate("toolbar");
            Assert.Equal("about", vm.SelectedItem.Key);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void The_look_is_chosen_on_the_settings_page()
    {
        TestServices.EnsureInitialized("vi");
        var store = AppHost.Get<UserDataStore>();
        var before = store.Settings.Theme.Mode;
        using var vm = ActivatorUtilities.CreateInstance<GeneralPageViewModel>(AppHost.Services);
        try
        {
            vm.ThemeMode = vm.ThemeModes.Single(m => m.Value == ThemeMode.Dark);
            Assert.Equal(ThemeMode.Dark, store.Settings.Theme.Mode);
        }
        finally
        {
            store.Settings.Theme.Mode = before;
            store.SaveSettings();
        }
    }

    [AvaloniaFact]
    public void Gestures_an_earlier_version_changed_can_only_go_back_to_the_default()
    {
        TestServices.EnsureInitialized("vi");
        var store = AppHost.Get<UserDataStore>();
        store.Settings.Triggers = TriggerGesture.Defaults();
        using var vm = ActivatorUtilities.CreateInstance<GeneralPageViewModel>(AppHost.Services);
        Assert.False(vm.HasOldTriggers); // nothing to show to who never changed them
        try
        {
            store.Settings.Triggers[0].Modifiers = ModifierKeys.Alt;
            Assert.True(vm.HasOldTriggers);
            store.Settings.ExcludedProcesses = ["acad", "excel"];
            Assert.Contains("acad, excel", vm.OldTriggersHint);

            vm.ResetTriggersCommand.Execute(null);

            Assert.False(vm.HasOldTriggers);
            Assert.True(TriggerGesture.AreDefaults(store.Settings.Triggers));
            Assert.Empty(store.Settings.ExcludedProcesses);
        }
        finally
        {
            store.Settings.Triggers = TriggerGesture.Defaults();
            store.Settings.ExcludedProcesses = [];
            store.SaveSettings();
        }
    }

    [AvaloniaFact]
    public void Watch_folders_are_on_the_settings_page_with_what_an_earlier_version_set()
    {
        TestServices.EnsureInitialized("vi");
        var store = AppHost.Get<UserDataStore>();
        var rule = new WatchRule { Enabled = false, Folder = "/quet", PresetId = "to-docx", Include = ["*.pdf"], FileNamePattern = "{name}_moi" };
        store.Settings.WatchFolders.Add(rule);
        using var vm = ActivatorUtilities.CreateInstance<GeneralPageViewModel>(AppHost.Services);
        var window = new Window { Width = 900, Height = 1600, Content = new GeneralPage { DataContext = vm } };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        try
        {
            Assert.Single(window.GetVisualDescendants().OfType<WatchFoldersPage>());
            Assert.Equal(5, vm.Watch!.Presets.Count);
            var item = vm.Watch.Rules.Single(r => r.Rule == rule);
            Assert.Equal("to-docx", item.Preset?.Value);
            Assert.Contains("*.pdf", item.OldOptions);
            Assert.Contains("{name}_moi", item.OldOptions);

            item.ClearOldOptionsCommand.Execute(null);

            Assert.False(item.HasOldOptions);
            Assert.Empty(rule.Include);
            Assert.Equal("", rule.FileNamePattern);
        }
        finally
        {
            window.Close();
            store.Settings.WatchFolders.Remove(rule);
            store.SaveSettings();
        }
    }
}
