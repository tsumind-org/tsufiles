// TsuFiles (LO-0040, INSTALL_LOCATIONS.md mục 1B): what the uninstaller does first, and from where.
//
// Trình gỡ chạy từ thư mục cài không xoá được chính nó, nên chép mình ra chỗ khác rồi chạy tiếp từ bản sao. Với bản cài
// theo máy, bản sao chạy với quyền quản trị: nó KHÔNG được nằm ở chỗ người dùng thường ghi được (%TEMP%, %LOCALAPPDATA%),
// vì mã độc quyền thường có thể thay tệp trong khe trước UAC rồi được người dùng bấm "Có" (leo thang quyền). Vì vậy:
// 1. Chưa có quyền quản trị: xin quyền cho chính uninstall.exe trong thư mục cài (Program Files), không bao giờ cho bản sao.
// 2. Đã có quyền: tiến trình đã nâng quyền tự chép bản sao vào thư mục chỉ quản trị ghi được (%ProgramData%, ACL hạn chế).

namespace TsuFiles.Setup.Installation;

public enum UninstallStepKind
{
    /// <summary>Ask for administrator rights for <see cref="UninstallStep.Elevate"/> and wait.</summary>
    Elevate,

    /// <summary>Copy the uninstaller into a new folder in %TEMP% and continue from there (a per-user install, or a sandbox).</summary>
    CopyToUserTemp,

    /// <summary>Copy the uninstaller into a new folder only administrators can write to, and continue from there with the same rights.</summary>
    CopyToAdminFolder,

    /// <summary>Uninstall (this is the copy, or it already runs from outside the install folder).</summary>
    Uninstall,
}

/// <param name="Elevate">With <see cref="UninstallStepKind.Elevate"/>: the uninstaller in the install folder.</param>
public readonly record struct UninstallStep(UninstallStepKind Kind, string? Elevate = null);

public static class UninstallPlan
{
    /// <summary>Name of the folder the uninstaller's copy runs from (prefix; a GUID follows).</summary>
    public const string CopyFolderPrefix = "TsuFiles-Uninstall-";

    /// <param name="exe">The running uninstaller.</param>
    /// <param name="folder">The install folder (full path, no trailing separator).</param>
    /// <param name="elevated">Whether this process has administrator rights.</param>
    /// <param name="sandbox">A /SANDBOX run: nothing asks for administrator rights.</param>
    public static UninstallStep Next(string exe, string folder, InstallScope scope, bool elevated, bool sandbox)
    {
        var machine = scope == InstallScope.Machine && !sandbox;
        if (machine && !elevated)
        {
            // Never the running file when it is a copy: only the one in the install folder, which only administrators can change.
            return new UninstallStep(UninstallStepKind.Elevate, Path.Combine(folder, SetupNames.UninstallerExe));
        }
        var exeFolder = Path.TrimEndingDirectorySeparator(Path.GetDirectoryName(exe)!);
        if (!exeFolder.Equals(folder, StringComparison.OrdinalIgnoreCase))
            return new UninstallStep(UninstallStepKind.Uninstall);
        return new UninstallStep(machine ? UninstallStepKind.CopyToAdminFolder : UninstallStepKind.CopyToUserTemp);
    }

    /// <summary>The folder the new copy's folder goes into.</summary>
    public static string CopyParent(UninstallStepKind kind, Platform.SetupPaths paths) =>
        kind == UninstallStepKind.CopyToAdminFolder ? paths.ProgramData : paths.Temp;

    /// <summary>Whether <paramref name="exeFolder"/> is a copy's folder made by <see cref="Next"/>.</summary>
    public static bool IsCopyFolder(string exeFolder) =>
        Path.GetFileName(exeFolder).StartsWith(CopyFolderPrefix, StringComparison.OrdinalIgnoreCase);
}
