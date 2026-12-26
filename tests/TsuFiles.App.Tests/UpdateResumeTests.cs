// Phase CN2c-2 (APP_INTEGRITY.md 2.7 bước 4, ca (a)): sau cập nhật, bản mới mở lại đúng trang đang mở lúc bấm Cập nhật.

using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using TsuFiles.App.Services;
using TsuFiles.App.ViewModels;

namespace TsuFiles.App.Tests;

[Collection("MainWindow")] // dùng chung cửa sổ chính với các test MainWindow*
public sealed class UpdateResumeTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 10, 0, 0, TimeSpan.Zero);
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "tsufiles-resume-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
            Directory.Delete(_dir, recursive: true);
    }

    private string FilePath => Path.Combine(_dir, UpdateResume.FileName);

    [Fact]
    public void Saved_state_is_taken_once()
    {
        UpdateResume.Save(_dir, new UpdateResume("engines", WindowShown: true), Now);

        Assert.Equal(new UpdateResume("engines", true), UpdateResume.Take(_dir, Now.AddMinutes(2)));
        Assert.False(File.Exists(FilePath));
        Assert.Null(UpdateResume.Take(_dir, Now.AddMinutes(2)));
    }

    [Fact]
    public void Tray_only_state_keeps_no_page()
    {
        UpdateResume.Save(_dir, new UpdateResume(null, WindowShown: false), Now);
        Assert.Equal(new UpdateResume(null, false), UpdateResume.Take(_dir, Now));
    }

    [Theory]
    [InlineData(31)]   // bản cập nhật không xong, tệp từ lần trước
    [InlineData(-5)]   // thời điểm ở tương lai
    public void Stale_or_future_state_is_ignored_and_deleted(int minutesLater)
    {
        UpdateResume.Save(_dir, new UpdateResume("engines", true), Now);
        Assert.Null(UpdateResume.Take(_dir, Now.AddMinutes(minutesLater)));
        Assert.False(File.Exists(FilePath));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("""{"v":2,"shown":true,"at":1796724000}""")]
    [InlineData("""{"v":1,"shown":"yes","at":1796724000}""")]
    [InlineData("""{"v":1,"shown":true,"at":1796724000,"page":"../../etc"}""")]
    [InlineData("""{"v":1,"shown":true,"at":1796724000,"page":42}""")]
    [InlineData("""{"v":1.5,"shown":true,"at":1796724000}""")]
    public void Malformed_state_is_ignored_and_deleted(string content)
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(FilePath, content);
        Assert.Null(UpdateResume.Take(_dir, DateTimeOffset.FromUnixTimeSeconds(1796724000)));
        Assert.False(File.Exists(FilePath));
    }

    [Fact]
    public void Missing_file_is_nothing() => Assert.Null(UpdateResume.Take(_dir, Now));

    [Fact]
    public void Invalid_page_is_not_written()
    {
        UpdateResume.Save(_dir, new UpdateResume("Not A Key!", true), Now);
        Assert.DoesNotContain("Not A Key", File.ReadAllText(FilePath));
        Assert.Equal(new UpdateResume(null, true), UpdateResume.Take(_dir, Now));
    }

    // (a) gói hợp lệ ⇒ sau khi cài, bản mới mở lại đúng màn hình: lưu trang lúc bấm Cập nhật, khởi động lại với --whats-new.
    [AvaloniaFact]
    public void New_version_reopens_the_page_that_was_open()
    {
        TestServices.EnsureInitialized("vi");
        var windows = AppHost.Get<WindowService>();
        windows.ShowMain("engines");
        Assert.Equal(new UpdateResume("engines", true), windows.CurrentView());
        UpdateResume.Save(_dir, windows.CurrentView(), DateTimeOffset.UtcNow);
        // Cửa sổ mới tự nhớ trang cuối: đổi sang trang khác trước để test chứng minh trang lấy từ tệp lưu.
        windows.ShowMain("home");
        windows.Main!.HideToTray(); // Setup đóng app; bản mới bắt đầu ở khay
        Dispatcher.UIThread.RunJobs();

        Assert.True(windows.ResumeAfterUpdate(_dir));

        var vm = Assert.IsType<MainWindowViewModel>(windows.Main!.DataContext);
        Assert.Equal("engines", vm.SelectedItem!.Key);
        Assert.True(windows.Main.IsVisible);
        Assert.False(windows.ResumeAfterUpdate(_dir)); // chỉ một lần
        windows.Main.HideToTray();
    }

    [AvaloniaFact]
    public void Update_from_the_tray_stays_in_the_tray()
    {
        TestServices.EnsureInitialized("vi");
        UpdateResume.Save(_dir, new UpdateResume(null, WindowShown: false), DateTimeOffset.UtcNow);
        Assert.False(AppHost.Get<WindowService>().ResumeAfterUpdate(_dir));
    }
}
