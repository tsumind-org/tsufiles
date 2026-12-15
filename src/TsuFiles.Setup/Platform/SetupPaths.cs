// The folders Setup reads and writes besides the install folder. A /SANDBOX run and the tests put all of them into a
// scratch folder.

using TsuFiles.Core.Settings;

namespace TsuFiles.Setup.Platform;

/// <param name="ProgramFiles">Default parent of a per-machine install (Inno Setup's {autopf}).</param>
/// <param name="UserPrograms">Default parent of a per-user install (%LocalAppData%\Programs).</param>
/// <param name="CommonStartMenu">All users' Start menu programs folder.</param>
/// <param name="UserStartMenu">This user's Start menu programs folder.</param>
/// <param name="CommonDesktop">All users' desktop.</param>
/// <param name="UserDesktop">This user's desktop.</param>
/// <param name="AppData">%APPDATA%: TsuFiles's settings are in AppData\TsuMIND\TsuFiles (CN2b; 2.4.1: AppData\TsuFiles,
/// 2.4.0-vn.*: AppData\Filee).</param>
/// <param name="LocalAppData">%LocalAppData%: logs and downloaded engines (LocalAppData\TsuMIND\TsuFiles), TsuFiles 1.1's
/// Velopack copy.</param>
/// <param name="Temp">Setup's temporary files.</param>
/// <param name="SystemFolder">System32 (the Microsoft C++ runtime, if installed).</param>
/// <param name="ProgramData">%ProgramData%: the copy a per-machine uninstall runs from, in a folder only administrators can
/// write to (TsuFiles, LO-0040).</param>
public sealed record SetupPaths(
    string ProgramFiles,
    string UserPrograms,
    string CommonStartMenu,
    string UserStartMenu,
    string CommonDesktop,
    string UserDesktop,
    string AppData,
    string LocalAppData,
    string Temp,
    string SystemFolder,
    string ProgramData)
{
    /// <summary>TsuFiles's settings folder (UserDataStore.DefaultDirectory without TSUFILES_DATA_DIR, once copied).</summary>
    public string SettingsFolder => DataLocations.UserDataFolder(AppData, publisherLayout: true);

    /// <summary>
    /// TsuFiles: thư mục dữ liệu của bản 2.4.1 (AppData\TsuFiles). Ứng dụng chép sang <see cref="SettingsFolder"/> ở lần
    /// chạy đầu và giữ bản này tới TM11 (CN2b); gỡ cài đặt kèm "xoá cài đặt" xoá cả hai.
    /// </summary>
    public string LegacySettingsFolder => DataLocations.LegacyUserDataFolder(AppData);

    /// <summary>Logs (UserDataStore.DefaultLogDirectory without TSUFILES_DATA_DIR).</summary>
    public string LogsFolder => DataLocations.LogFolder(AppData, LocalAppData, publisherLayout: true);

    /// <summary>Downloaded engines (EngineEnvironment.DownloadRoot).</summary>
    public string EnginesFolder => DataLocations.EnginesFolder(LocalAppData, publisherLayout: true);

    /// <summary>
    /// TsuFiles: engine đã tải của bản trước, mới nhất trước - 2.4.1 (LocalAppData\TsuFiles\engines), 2.4.0-vn.*
    /// (LocalAppData\Filee\engines). Ứng dụng chuyển sang <see cref="EnginesFolder"/> ở lần chạy đầu
    /// (LegacyDataMigration); Setup cập nhật chạy trước lần đó.
    /// </summary>
    public IReadOnlyList<string> LegacyEnginesFolders =>
    [
        DataLocations.LegacyEnginesFolder(LocalAppData),
        Path.Combine(LocalAppData, TsuFiles.Core.ForkDefaults.LegacyDataFolderName, DataLocations.EnginesFolderName),
    ];

    public string StartMenu(InstallScope scope) => scope == InstallScope.Machine ? CommonStartMenu : UserStartMenu;

    public string Desktop(InstallScope scope) => scope == InstallScope.Machine ? CommonDesktop : UserDesktop;

    /// <summary>
    /// TsuFiles (INSTALL_LOCATIONS.md mục 2, Phase CN2a): thư mục Start menu của hệ TsuMIND, nơi lối tắt của bản cài mới nằm.
    /// Bản cập nhật có lối tắt ở gốc <see cref="StartMenu"/> (trước CN2a) giữ chỗ đó: dời đi có thể mất mục đã ghim.
    /// </summary>
    public string VendorStartMenu(InstallScope scope) => Path.Combine(StartMenu(scope), Installation.SetupNames.VendorFolder);

    /// <summary>
    /// TsuFiles (INSTALL_LOCATIONS.md mục 2, Phase CN2a): bản cài mới vào <c>&lt;Programs&gt;\TsuMIND\TsuFiles</c>; bản cập nhật
    /// giữ thư mục của nó (<see cref="Installation.PreviousInstall.Folder"/>).
    /// </summary>
    public string DefaultInstallFolder(InstallScope scope) =>
        Path.Combine(scope == InstallScope.Machine ? ProgramFiles : UserPrograms, Installation.SetupNames.VendorFolder,
            TsuFiles.Core.ForkDefaults.DataFolderName);

    /// <summary>This PC's folders.</summary>
    public static SetupPaths Real()
    {
        static string Folder(Environment.SpecialFolder folder) =>
            Environment.GetFolderPath(folder, Environment.SpecialFolderOption.DoNotVerify);
        var localAppData = Folder(Environment.SpecialFolder.LocalApplicationData);
        // A 64-bit process: ProgramFiles is "C:\Program Files", not the x86 one.
        return new SetupPaths(
            Folder(Environment.SpecialFolder.ProgramFiles),
            Path.Combine(localAppData, "Programs"),
            Folder(Environment.SpecialFolder.CommonPrograms),
            Folder(Environment.SpecialFolder.Programs),
            Folder(Environment.SpecialFolder.CommonDesktopDirectory),
            Folder(Environment.SpecialFolder.DesktopDirectory),
            Folder(Environment.SpecialFolder.ApplicationData),
            localAppData,
            Path.GetTempPath(),
            Environment.SystemDirectory,
            Folder(Environment.SpecialFolder.CommonApplicationData));
    }

    /// <summary>Every folder inside <paramref name="root"/> (System32 stays the real one: it is only read).</summary>
    public static SetupPaths Sandbox(string root)
    {
        root = Path.GetFullPath(root);
        string Sub(string name) => Path.Combine(root, name);
        return new SetupPaths(
            Sub("Program Files"),
            Sub(Path.Combine("LocalAppData", "Programs")),
            Sub(Path.Combine("ProgramData", "Start Menu", "Programs")),
            Sub(Path.Combine("AppData", "Start Menu", "Programs")),
            Sub(Path.Combine("Public", "Desktop")),
            Sub("Desktop"),
            Sub("AppData"),
            Sub("LocalAppData"),
            Sub("Temp"),
            Environment.SystemDirectory,
            Sub("ProgramData"));
    }
}
