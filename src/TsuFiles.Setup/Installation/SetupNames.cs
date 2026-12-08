// Names Setup shares with Filee 1.x's Inno Setup installer, the app and Windows. Changing one breaks updates.

namespace TsuFiles.Setup.Installation;

public static class SetupNames
{
    /// <summary>
    /// Inno Setup's AppId of Filee (installer/Filee.iss, 1.x). Apps &amp; Features lists Filee under the uninstall key
    /// "{id}_is1"; Setup keeps that key, so an update from 1.x leaves one entry.
    /// </summary>
    public const string AppGuid = "C8686E06-8327-40A2-B0F7-3DEDD61D9248";

    public const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\{" + AppGuid + "}_is1";

    /// <summary>TsuFiles 1.1 and earlier: Velopack installed it per user and registered it here (HKCU).</summary>
    public const string VelopackUninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Filee";

    public const string MachineEnvironmentKey = @"SYSTEM\CurrentControlSet\Control\Session Manager\Environment";
    public const string UserEnvironmentKey = "Environment";

    /// <summary>TsuFiles's startup entry is the value <see cref="AppName"/> here (HKCU; WindowsPlatformServices writes it).</summary>
    public const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public const string AppName = TsuFiles.Core.ForkDefaults.DisplayName;

    /// <summary>TsuFiles 2.4.0-vn.* (and Filee): the startup value's name before 2.4.1.</summary>
    public const string LegacyAppName = "Filee";

    /// <summary>TsuFiles: tên hiển thị trong Apps &amp; Features (AppName vẫn là tên giá trị registry nội bộ).</summary>
    public const string DisplayName = TsuFiles.Core.ForkDefaults.DisplayName;

    // TsuFiles: nhà phát hành của bản fork.
    public const string Publisher = "TsuMIND";

    /// <summary>TsuFiles (INSTALL_LOCATIONS.md mục 1.4): thư mục chung của hệ TsuMIND cho chương trình và lối tắt Start menu.</summary>
    public const string VendorFolder = Publisher;
    public const string AppExe = "TsuFiles.exe";

    /// <summary>TsuFiles 2.4.0-vn.* (and Filee): the app was Filee.exe. Setup still closes, cleans up and takes it over.</summary>
    public const string LegacyAppExe = "Filee.exe";

    /// <summary>The app in <paramref name="folder"/>: TsuFiles.exe, or Filee.exe of an installation not yet updated.</summary>
    public static string AppExeIn(string folder)
    {
        var exe = Path.Combine(folder, AppExe);
        var legacy = Path.Combine(folder, LegacyAppExe);
        return !File.Exists(exe) && File.Exists(legacy) ? legacy : exe;
    }

    /// <summary>TsuFiles (CN2c-3): <paramref name="path"/> is the app (TsuFiles.exe, or Filee.exe of 2.4.0-vn.*).</summary>
    public static bool IsAppExe(string path)
    {
        var name = Path.GetFileName(path);
        return name.Equals(AppExe, StringComparison.OrdinalIgnoreCase) || name.Equals(LegacyAppExe, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The uninstaller next to TsuFiles.exe (UpdateService.IsInstalled looks for it).</summary>
    public const string UninstallerExe = "uninstall.exe";

    /// <summary>The list of installed files next to TsuFiles.exe: what the uninstaller removes and an update replaces.</summary>
    public const string InstallRecordFile = "uninstall.json";

    /// <summary>The "tsufiles" command (cli\tsufiles.cmd; 2.4.0-vn.*: "filee", cli\filee.cmd), the folder Setup puts on PATH.</summary>
    public const string CliFolder = "cli";

    /// <summary>Inno Setup's uninstaller files, removed when Setup takes over a 1.x installation.</summary>
    public static readonly IReadOnlyList<string> InnoUninstallerFiles = ["unins000.exe", "unins000.dat", "unins000.msg"];

    /// <summary>Start menu and desktop shortcut name.</summary>
    // TsuFiles: lối tắt mang tên hiển thị; lối tắt "Filee.lnk" của bản cài cũ (Filee gốc, 1.x) được dọn khi cài/gỡ.
    public const string ShortcutName = TsuFiles.Core.ForkDefaults.DisplayName + ".lnk";

    /// <summary>TsuFiles: tên lối tắt của Filee gốc (Velopack 1.1, Inno Setup 1.x và Setup 2.x của upstream).</summary>
    public const string LegacyShortcutName = "Filee.lnk";

    /// <summary>TsuFiles: lối tắt của các bản cũ, dọn khi cài/gỡ: Filee gốc và TsuFiles 2.4.0-vn.* (tsudev-files.lnk).</summary>
    public static readonly IReadOnlyList<string> LegacyShortcutNames =
        [LegacyShortcutName, TsuFiles.Core.ForkDefaults.LegacyInstalledName + ".lnk"];

    /// <summary>Registry values Setup adds to the uninstall key (Inno Setup kept the same in "Inno Setup: …").</summary>
    public const string TasksValue = "Filee Setup: Tasks";
    public const string LanguageValue = "Filee Setup: Language";
    public const string ScopeValue = "Filee Setup: Scope";
    public const string InnoTasksValue = "Inno Setup: Selected Tasks";
    public const string InnoAppPathValue = "Inno Setup: App Path";
    public const string InnoVersionValue = "Inno Setup: Setup Version";
    public const string InnoLanguageValue = "Inno Setup: Language";

    /// <summary>Windows 10 1809: the oldest Windows TsuFiles runs on (Inno Setup's MinVersion).</summary>
    public const int MinimumBuild = 17763;

    /// <summary>Where Microsoft offers the Visual C++ Redistributable (x64).</summary>
    public const string VcRedistUrl = "https://aka.ms/vs/17/release/vc_redist.x64.exe";
}
