// TsuFiles (REL1 R4): tên nguồn dài trong "Chuyển đổi gần đây" phải co lại, không đè lên các nút của thẻ.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using TsuFiles.App.Services;
using TsuFiles.App.ViewModels;
using TsuFiles.App.Views;
using TsuFiles.App.Views.Pages;
using TsuFiles.Core.Conversion;
using TsuFiles.Core.History;
using TsuFiles.Core.Localization;
using TsuFiles.Core.Settings;

namespace TsuFiles.App.Tests;

[Collection("MainWindow")]
public class HomeHistoryCardTests
{
    [AvaloniaFact]
    public void A_long_source_name_is_trimmed_before_the_buttons()
    {
        TestServices.EnsureInitialized("vi");
        var folder = Directory.CreateTempSubdirectory("tsufiles-home-card-").FullName;
        var output = Path.Combine(folder, "ket-qua.txt");
        File.WriteAllText(output, "x");
        var store = AppHost.Get<UserDataStore>();
        var before = store.History.ToList();
        store.ClearHistory();
        store.AddHistory(new HistoryEntry
        {
            Sources = [Path.Combine(folder, string.Concat(Enumerable.Repeat("Bao cao ra soat ", 8)) + ".pdf")],
            Outputs = [output],
            State = JobState.Completed,
            FinishedAt = DateTime.Now,
        });
        var vm = new MainWindowViewModel(AppHost.Services, AppHost.Get<ILocalizer>(), AppHost.Get<UpdateService>(), store);
        vm.Navigate("home");
        var window = new MainWindow { DataContext = vm, Width = 840, Height = 820 };
        window.Show();
        try
        {
            for (var i = 0; i < 20; i++)
            {
                Dispatcher.UIThread.RunJobs();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            }
            var card = window.GetVisualDescendants().OfType<HomePage>().Single()
                .GetVisualDescendants().OfType<Border>().Single(b => b.Classes.Contains("history-card"));
            double Left(Visual v) => v.TranslatePoint(new Point(), card)!.Value.X;
            var buttons = card.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible).Min(Left);
            var captions = card.GetVisualDescendants().OfType<TextBlock>()
                .Where(t => t.Classes.Contains("caption") && t.IsEffectivelyVisible).ToList();
            Assert.Equal(3, captions.Count); // tên nguồn, dấu chấm, giờ
            Assert.All(captions, t => Assert.True(Left(t) + t.Bounds.Width <= buttons, $"'{t.Text}' lấn vào nút"));
        }
        finally
        {
            window.Close();
            store.ClearHistory();
            foreach (var entry in Enumerable.Reverse(before))
                store.AddHistory(entry);
            Directory.Delete(folder, true);
        }
    }
}
