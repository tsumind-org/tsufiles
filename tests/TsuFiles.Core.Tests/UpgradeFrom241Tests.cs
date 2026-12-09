// TsuFiles (CN2b, INSTALL_LOCATIONS.md mục 6-7): nâng cấp từ v2.4.1-vn.1 sang bố cục TsuMIND\TsuFiles trên Windows:
// dữ liệu được CHÉP (chỗ cũ giữ tới TM11), engine được CHUYỂN, nhật ký sang LocalAppData\TsuMIND\TsuFiles\Logs.

using TsuFiles.Core.History;
using TsuFiles.Core.Settings;

namespace TsuFiles.Core.Tests;

public class UpgradeFrom241Tests
{
    private static string Write(string path, string content = "x")
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        return path;
    }

    private sealed record Machine(TempDir Dir, string AppData, string Local) : IDisposable
    {
        public string Old => Path.Combine(AppData, "TsuFiles");
        public string New => Path.Combine(AppData, "TsuMIND", "TsuFiles");
        public string OldEngines => Path.Combine(Local, "TsuFiles", "engines");
        public string NewEngines => Path.Combine(Local, "TsuMIND", "TsuFiles", "Data", "engines");
        public void Dispose() => Dir.Dispose();
    }

    private static Machine NewMachine()
    {
        var dir = new TempDir();
        return new Machine(dir, Path.Combine(dir.Path, "Roaming"), Path.Combine(dir.Path, "Local"));
    }

    [Fact]
    public void The_folders_follow_the_TsuMIND_layout_on_Windows_and_stay_elsewhere()
    {
        Assert.Equal(Path.Combine("R", "TsuMIND", "TsuFiles"), DataLocations.UserDataFolder("R", publisherLayout: true));
        Assert.Equal(Path.Combine("L", "TsuMIND", "TsuFiles", "Logs"), DataLocations.LogFolder("R", "L", publisherLayout: true));
        Assert.Equal(Path.Combine("L", "TsuMIND", "TsuFiles", "Data", "engines"), DataLocations.EnginesFolder("L", publisherLayout: true));

        Assert.Equal(Path.Combine("R", "TsuFiles"), DataLocations.UserDataFolder("R", publisherLayout: false));
        Assert.Equal(Path.Combine("R", "TsuFiles", "logs"), DataLocations.LogFolder("R", "L", publisherLayout: false));
        Assert.Equal(Path.Combine("L", "TsuFiles", "engines"), DataLocations.EnginesFolder("L", publisherLayout: false));
    }

    [Fact]
    public void The_running_platform_gets_its_layout()
    {
        Assert.Equal(OperatingSystem.IsWindows(), DataLocations.UsesPublisherLayout);
        if (UserDataStore.OverrideDirectory is not null)
            return;
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        Assert.Equal(DataLocations.LogFolder(appData, local, OperatingSystem.IsWindows()), UserDataStore.DefaultLogDirectory);
        // Không bao giờ nằm dưới thư mục chương trình (INSTALL_LOCATIONS.md mục 4).
        Assert.False(UserDataStore.DefaultDirectory.StartsWith(AppContext.BaseDirectory, StringComparison.OrdinalIgnoreCase));
        Assert.False(UserDataStore.DefaultLogDirectory.StartsWith(AppContext.BaseDirectory, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Upgrading_from_2_4_1_keeps_settings_presets_and_history()
    {
        using var m = NewMachine();
        // Dữ liệu do chính UserDataStore ghi ở chỗ của bản 2.4.1 (cùng định dạng tệp).
        var before = new UserDataStore(m.Old);
        before.Load();
        before.Settings.Language = "en";
        before.SaveSettings();
        var removed = before.Presets[0].Id;
        before.Presets.RemoveAt(0);
        before.SaveLibrary();
        before.AddHistory(new HistoryEntry { JobId = "job-241", PresetName = "PDF" });
        var presetCount = before.Presets.Count;
        Write(Path.Combine(m.Old, "explorer-menu.txt"), "Chuyển đổi bằng TsuFiles");
        Write(Path.Combine(m.Old, "logs", "tsufiles-20261201.log"), "old log");
        Write(Path.Combine(m.OldEngines, "pandoc", ".filee-component"), "3.6");
        Write(Path.Combine(m.OldEngines, "ocr-languages", "vie.traineddata"), "vie");
        var oldFiles = Directory.GetFiles(m.Old, "*", SearchOption.AllDirectories)
            .ToDictionary(f => Path.GetRelativePath(m.Old, f), File.ReadAllBytes);

        var steps = LegacyDataMigration.Run(m.AppData, m.Local, publisherLayout: true);

        Assert.Contains(steps, s => s.To == m.New && s.Outcome == LegacyDataMigration.Outcome.Copied);
        Assert.Contains(steps, s => s.To == m.NewEngines && s.Outcome == LegacyDataMigration.Outcome.Moved);

        // Chép đủ, từng byte; chỗ cũ còn nguyên (giữ tới TM11).
        foreach (var (relative, bytes) in oldFiles)
        {
            Assert.Equal(bytes, File.ReadAllBytes(Path.Combine(m.Old, relative)));
            if (!relative.StartsWith("logs", StringComparison.Ordinal))
                Assert.Equal(bytes, File.ReadAllBytes(Path.Combine(m.New, relative)));
        }
        // Nhật ký không chép (nhật ký mới ở LocalAppData\TsuMIND\TsuFiles\Logs); dấu đã chép có ghi chỗ nguồn.
        Assert.False(Directory.Exists(Path.Combine(m.New, "logs")));
        Assert.StartsWith(Path.GetFullPath(m.Old), File.ReadAllText(Path.Combine(m.New, LegacyDataMigration.MarkerFileName)));
        Assert.Empty(Directory.GetDirectories(Path.Combine(m.AppData, "TsuMIND"), ".TsuFiles-dang-chep-*"));

        // Engine: chuyển (không chép đôi vài GB), LocalAppData\TsuFiles trống thì bỏ.
        Assert.Equal("3.6", File.ReadAllText(Path.Combine(m.NewEngines, "pandoc", ".filee-component")));
        Assert.Equal("vie", File.ReadAllText(Path.Combine(m.NewEngines, "ocr-languages", "vie.traineddata")));
        Assert.False(Directory.Exists(Path.Combine(m.Local, "TsuFiles")));

        // Ứng dụng mới đọc chỗ mới và thấy đủ cài đặt, preset, lịch sử.
        Assert.Equal(m.New, DataLocations.ResolveUserDataFolder(m.AppData, publisherLayout: true));
        var after = new UserDataStore(m.New);
        after.Load();
        Assert.Equal("vi", after.Settings.Language); // ADR-0021: tiếng Anh của 2.4.1 thành tiếng Việt
        Assert.Equal(presetCount, after.Presets.Count);
        Assert.DoesNotContain(after.Presets, p => p.Id == removed);
        Assert.Contains(after.History, h => h.JobId == "job-241");
    }

    [Fact]
    public void Upgrading_from_2_4_0_goes_straight_to_the_new_folders()
    {
        using var m = NewMachine();
        Write(Path.Combine(m.AppData, "Filee", "settings.json"), "{\"language\":\"vi\"}");
        Write(Path.Combine(m.Local, "Filee", "engines", "ffmpeg", ".filee-component"), "7");

        LegacyDataMigration.Run(m.AppData, m.Local, publisherLayout: true);

        Assert.Equal("{\"language\":\"vi\"}", File.ReadAllText(Path.Combine(m.New, "settings.json")));
        Assert.True(File.Exists(Path.Combine(m.Old, "settings.json")));
        Assert.Equal("7", File.ReadAllText(Path.Combine(m.NewEngines, "ffmpeg", ".filee-component")));
        Assert.False(Directory.Exists(Path.Combine(m.Local, "Filee")));
    }

    [Fact]
    public void Running_again_copies_nothing_and_keeps_newer_changes()
    {
        using var m = NewMachine();
        Write(Path.Combine(m.Old, "settings.json"), "2.4.1");
        LegacyDataMigration.Run(m.AppData, m.Local, publisherLayout: true);
        Write(Path.Combine(m.New, "settings.json"), "changed in the new version");
        Write(Path.Combine(m.Old, "settings.json"), "2.4.1 ran again");

        Assert.Empty(LegacyDataMigration.Run(m.AppData, m.Local, publisherLayout: true));

        Assert.Equal("changed in the new version", File.ReadAllText(Path.Combine(m.New, "settings.json")));
    }

    [Fact]
    public void An_empty_new_folder_is_filled()
    {
        using var m = NewMachine();
        Write(Path.Combine(m.Old, "settings.json"), "2.4.1");
        Directory.CreateDirectory(m.New);

        Assert.Equal(LegacyDataMigration.Outcome.Copied, LegacyDataMigration.CopyFolder(m.Old, m.New, "logs"));
        Assert.Equal("2.4.1", File.ReadAllText(Path.Combine(m.New, "settings.json")));
    }

    [Fact]
    public void Until_the_copy_is_done_the_app_keeps_using_the_old_folder()
    {
        using var m = NewMachine();
        // Không có dữ liệu cũ: chỗ mới.
        Assert.Equal(m.New, DataLocations.ResolveUserDataFolder(m.AppData, publisherLayout: true));
        // Có dữ liệu cũ, chưa chép (lần chép hỏng): chỗ cũ, để lần sau còn chép được.
        Write(Path.Combine(m.Old, "settings.json"));
        Assert.Equal(m.Old, DataLocations.ResolveUserDataFolder(m.AppData, publisherLayout: true));
        // Linux/macOS: luôn chỗ của 2.4.1.
        Assert.Equal(m.Old, DataLocations.ResolveUserDataFolder(m.AppData, publisherLayout: false));
    }

    [Fact]
    public void A_left_over_copy_is_cleaned_and_a_fresh_one_made()
    {
        using var m = NewMachine();
        Write(Path.Combine(m.Old, "settings.json"), "2.4.1");
        var stale = Directory.CreateDirectory(Path.Combine(m.AppData, "TsuMIND", ".TsuFiles-dang-chep-old"));
        Write(Path.Combine(stale.FullName, "settings.json"), "half");
        stale.CreationTimeUtc = DateTime.UtcNow.AddDays(-1);

        Assert.Equal(LegacyDataMigration.Outcome.Copied, LegacyDataMigration.CopyFolder(m.Old, m.New, "logs"));

        Assert.False(Directory.Exists(stale.FullName));
        Assert.Equal("2.4.1", File.ReadAllText(Path.Combine(m.New, "settings.json")));
    }

    [Fact]
    public void App_and_command_line_copying_at_once_end_with_one_copy()
    {
        using var m = NewMachine();
        for (var i = 0; i < 50; i++)
            Write(Path.Combine(m.Old, "presets", $"p{i}.json"), new string('x', 1000 + i));

        var outcomes = new LegacyDataMigration.Outcome[4];
        Parallel.For(0, outcomes.Length, i => outcomes[i] = LegacyDataMigration.CopyFolder(m.Old, m.New, "logs"));

        Assert.Equal(1, outcomes.Count(o => o == LegacyDataMigration.Outcome.Copied));
        Assert.Equal(50, Directory.GetFiles(Path.Combine(m.New, "presets")).Length);
        Assert.Empty(Directory.GetDirectories(Path.Combine(m.AppData, "TsuMIND"), ".TsuFiles-dang-chep-*"));
    }
}
