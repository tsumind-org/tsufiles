// TsuFiles (Phase SEC-GO, INSTALL_LOCATIONS.md mục 1B): the folder of a per-machine install outside Program Files.
//
// Bản cài theo máy chạy với quyền của mọi tài khoản, và uninstall.exe của nó được xin quyền quản trị: người dùng thường KHÔNG được
// sửa thư mục đó. Program Files đã vậy sẵn; thư mục tự chọn (vd. D:\TsuFiles) kế thừa quyền của ổ đĩa, thường cho mọi tài khoản sửa.
// Vì vậy với bản cài mới:
// 1. Mọi thư mục cha đã có phải là chỗ tài khoản thường không xoá/đổi tên/đổi quyền được (nếu không, họ thay cả nhánh thư mục).
// 2. Thư mục chưa có thì tạo với quyền của AdminOnlyFolder ngay từ lúc tạo; thư mục trống thì đặt quyền đó.
// 3. Thư mục đã có tệp khác thì không đổi quyền của người dùng, chỉ nhận khi nó đã an toàn.
// Bản cập nhật không bao giờ bị chặn (bản vá bảo mật phải tới được máy): siết quyền khi thư mục chỉ có tệp của TsuFiles, còn lại ghi nhật ký.

using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using TsuFiles.Setup.Installation;

namespace TsuFiles.Setup.Platform;

[SupportedOSPlatform("windows")]
internal static class MachineInstallFolder
{
    /// <summary>Rights that let an account replace a folder (or what is in it) by way of its parent.</summary>
    private const FileSystemRights ReplaceRights = FileSystemRights.Delete | FileSystemRights.DeleteSubdirectoriesAndFiles
        | FileSystemRights.ChangePermissions | FileSystemRights.TakeOwnership;

    private const FileSystemRights WriteRights = ReplaceRights | FileSystemRights.WriteData | FileSystemRights.AppendData;

    /// <summary>
    /// Rights that let an account turn an entry scheduled for deletion, or its folder once emptied, into a link:
    /// FILE_WRITE_ATTRIBUTES alone is enough to set a reparse point.
    /// </summary>
    internal const FileSystemRights LinkRights = WriteRights | FileSystemRights.WriteAttributes;

    /// <summary>GENERIC_ALL and GENERIC_WRITE: in an entry that wasn't mapped to file rights.</summary>
    private const FileSystemRights GenericAll = (FileSystemRights)0x10000000;
    private const FileSystemRights GenericWrite = (FileSystemRights)0x40000000;

    private static readonly SecurityIdentifier[] Trusted =
    [
        new(WellKnownSidType.LocalSystemSid, null),
        new(WellKnownSidType.BuiltinAdministratorsSid, null),
        // NT SERVICE\TrustedInstaller: owns Windows' own folders and often the root of the system drive.
        new("S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464"),
    ];

    /// <summary>OWNER RIGHTS limits the owner, who is checked separately.</summary>
    private static readonly SecurityIdentifier OwnerRights = new("S-1-3-4");

    /// <summary>Throws when a new per-machine install must not go into <paramref name="folder"/>. Changes nothing.</summary>
    public static void Check(string folder, SetupLog log)
    {
        if (IsInProgramFiles(folder))
            return;
        if (Problem(folder) is not { } problem)
            return;
        log.Error($"Not a folder for a per-machine install: {problem}");
        throw new SetupException("installer.error.machine_folder", problem, folder);
    }

    /// <summary>
    /// Whether <paramref name="path"/> may be scheduled for deletion at the next restart. That deletion goes by path with
    /// SYSTEM's rights, so no standard account may be able to swap it, or a folder on the way, for a link meanwhile: the
    /// entry and its folder only administrators can change, the folders above only administrators can replace (SEC-UP).
    /// </summary>
    internal static bool SafeToDeleteByPath(string path)
    {
        try
        {
            var full = Path.GetFullPath(path);
            if (IsInProgramFiles(full))
                return true;
            var parent = new FileInfo(full).Directory;
            if (parent is not { Exists: true })
                return false;
            var directory = new DirectoryInfo(full);
            if (directory.Exists)
            {
                if (Weakness(directory, LinkRights) is not null)
                    return false;
            }
            else if (File.Exists(full)
                && Weakness(new FileInfo(full).GetAccessControl(AccessControlSections.Access | AccessControlSections.Owner), LinkRights) is not null)
            {
                return false;
            }
            if (Weakness(parent, LinkRights) is not null)
                return false;
            for (var above = parent.Parent; above is not null; above = above.Parent)
            {
                if (Weakness(above, ReplaceRights) is not null)
                    return false;
            }
            return true;
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or InvalidOperationException or PlatformNotSupportedException)
        {
            return false;
        }
    }

    private static string? Problem(string folder)
    {
        try
        {
            for (var parent = new DirectoryInfo(folder).Parent; parent is not null; parent = parent.Parent)
            {
                if (parent.Exists && Weakness(parent, ReplaceRights) is { } weakness)
                    return weakness;
            }
            var itself = new DirectoryInfo(folder);
            // An empty folder gets its permissions in Secure, but not a link to somewhere else.
            return !itself.Exists ? null
                : IsLink(itself) ? $"{folder} is a link"
                : itself.EnumerateFileSystemInfos().Any() ? Weakness(itself, WriteRights)
                : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or PlatformNotSupportedException)
        {
            return $"{folder}: {ex.Message}";
        }
    }

    /// <summary>
    /// Creates <paramref name="folder"/> for a per-machine install, or protects it. Call <see cref="Check"/> first for a new
    /// install (<paramref name="ownFiles"/> null).
    /// </summary>
    /// <param name="ownFiles">An update: the files TsuFiles installed (relative); never throws because of permissions then.</param>
    public static void Secure(string folder, IReadOnlyList<string>? ownFiles, SetupLog log)
    {
        if (IsInProgramFiles(folder))
            return;
        var itself = new DirectoryInfo(folder);
        if (ownFiles is not null)
        {
            SecureUpdate(itself, ownFiles, log);
            return;
        }
        if (itself.Exists)
        {
            if (itself.EnumerateFileSystemInfos().Any())
                return; // Checked: already safe, with the user's own files in it.
            itself.SetAccessControl(AdminOnlyFolder.Security());
        }
        else
        {
            var missing = new Stack<DirectoryInfo>();
            for (var part = itself; part is { Exists: false }; part = part.Parent)
                missing.Push(part);
            while (missing.TryPop(out var part))
                part.Create(AdminOnlyFolder.Security());
        }
        // Someone else may have made it in between (Create then does nothing).
        itself.Refresh();
        if (IsLink(itself) || Weakness(itself, WriteRights) is not null || Problem(folder) is not null)
            throw new SetupException("installer.error.machine_folder", $"{folder} could not be protected", folder);
        log.Info($"{folder}: only administrators can change it");
    }

    private static void SecureUpdate(DirectoryInfo folder, IReadOnlyList<string> ownFiles, SetupLog log)
    {
        try
        {
            if (!folder.Exists)
                return;
            if (IsLink(folder))
                log.Warn($"{folder.FullName} is a link: its permissions stay");
            else if (Weakness(folder, WriteRights) is not { } weakness)
                log.Info($"{folder.FullName}: only administrators can change it");
            else if (InstalledFiles.Foreign(folder.EnumerateFileSystemInfos().Select(e => e.Name), ownFiles) is { } foreign)
                log.Warn($"{weakness}; it also holds {foreign}, so its permissions stay");
            else
            {
                folder.SetAccessControl(AdminOnlyFolder.Security());
                log.Info($"{folder.FullName}: now only administrators can change it ({weakness})");
            }
            if (Problem(folder.FullName) is { } problem)
                log.Warn($"Standard accounts can replace this per-machine install: {problem}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or PlatformNotSupportedException)
        {
            log.Warn($"Could not protect {folder.FullName}: {ex.Message}");
        }
    }

    private static string? Weakness(DirectoryInfo folder, FileSystemRights rights)
    {
        // The root of a drive can't be deleted or renamed, and Windows reports no link there.
        var isRoot = folder.Parent is null;
        if (!isRoot && IsLink(folder))
            return $"{folder.FullName} is a link";
        return Weakness(folder.GetAccessControl(AccessControlSections.Access | AccessControlSections.Owner), isRoot ? rights & ~FileSystemRights.Delete : rights) is { } who
            ? $"{who} can change {folder.FullName}"
            : null;
    }

    /// <summary>The first account that isn't an administrator's and has any of <paramref name="rights"/>, or null.</summary>
    internal static string? Weakness(FileSystemSecurity security, FileSystemRights rights)
    {
        // The owner may always change the permissions.
        var owner = security.GetOwner(typeof(SecurityIdentifier));
        if (owner is null || !Trusted.Contains(owner))
            return $"owner {owner?.Value ?? "unknown"}";
        foreach (FileSystemAccessRule rule in security.GetAccessRules(true, true, typeof(SecurityIdentifier)))
        {
            // Inherit-only: for what is created in the folder, which gets its own permissions.
            if (rule.AccessControlType != AccessControlType.Allow || (rule.PropagationFlags & PropagationFlags.InheritOnly) != 0)
                continue;
            if (Trusted.Contains(rule.IdentityReference) || rule.IdentityReference.Equals(OwnerRights))
                continue;
            if ((rule.FileSystemRights & (rights | GenericAll)) != 0
                || ((rights & FileSystemRights.WriteData) != 0 && (rule.FileSystemRights & GenericWrite) != 0))
                return rule.IdentityReference.Value;
        }
        return null;
    }

    private static bool IsLink(DirectoryInfo folder) => (folder.Attributes & FileAttributes.ReparsePoint) != 0;

    private static bool IsInProgramFiles(string folder) =>
        new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 }
            .Select(f => Environment.GetFolderPath(f, Environment.SpecialFolderOption.DoNotVerify))
            .Any(root => root.Length > 0 && Path.GetFullPath(folder).StartsWith(Path.TrimEndingDirectorySeparator(root) + '\\', StringComparison.OrdinalIgnoreCase));
}

/// <summary>What in an install folder is TsuFiles's.</summary>
internal static class InstalledFiles
{
    /// <summary>The first of <paramref name="entries"/> (names in the install folder) TsuFiles did not put there, or null.</summary>
    internal static string? Foreign(IEnumerable<string> entries, IReadOnlyList<string> ownFiles)
    {
        var own = ownFiles.Select(f => f.Split('\\', '/')[0])
            .Concat([SetupNames.UninstallerExe, SetupNames.InstallRecordFile])
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return entries.FirstOrDefault(e => !own.Contains(e) && !e.StartsWith(FileSwap.WorkFolderPrefix, StringComparison.OrdinalIgnoreCase));
    }
}
