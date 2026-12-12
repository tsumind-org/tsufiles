// TsuFiles (APP_INTEGRITY 2.2): đã dừng dịch vụ nền khi khoá phiên bản thì đổi cài đặt không được bật lại thư mục theo dõi.

using Avalonia.Headless.XUnit;
using Microsoft.Extensions.Logging.Abstractions;
using TsuFiles.App.Services;
using TsuFiles.Core.Settings;
using TsuFiles.Core.Watching;

namespace TsuFiles.App.Tests;

public class WatchFolderServiceTests
{
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Once_stopped_a_settings_change_does_not_restart_the_watchers(bool changePending)
    {
        TestServices.EnsureInitialized("vi");
        var directory = System.IO.Directory.CreateTempSubdirectory("tsufiles-watch-").FullName;
        var token = TestContext.Current.CancellationToken;
        try
        {
            var store = new UserDataStore(System.IO.Path.Combine(directory, "data"));
            store.Load();
            var rule = new WatchRule { Enabled = true, Folder = System.IO.Directory.CreateDirectory(System.IO.Path.Combine(directory, "in")).FullName, PresetId = "x" };
            store.Settings.WatchFolders.Add(rule);
            var service = new WatchFolderService(store, AppHost.Get<ConversionService>(), NullLogger<WatchFolderService>.Instance);
            service.Start();
            Assert.True(service.IsWatching(rule.Id));

            if (changePending)
                store.SaveSettings();
            await service.DisposeAsync();
            store.SaveSettings();
            await Task.Delay(TimeSpan.FromSeconds(2.5), token); // dài hơn ApplyDelay

            Assert.False(service.IsWatching(rule.Id));
        }
        finally
        {
            System.IO.Directory.Delete(directory, true);
        }
    }
}
