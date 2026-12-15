// TsuFiles (LO-0040, INSTALL_LOCATIONS.md mục 1B điểm 1): a new folder only SYSTEM and administrators can write to, for the
// copy of the uninstaller a per-machine uninstall runs with administrator rights.
//
// Thư mục mới nằm thẳng dưới %ProgramData% (cha do Windows đặt ACL: người dùng thường tạo được thư mục con nhưng không xoá/đổi
// tên được thư mục của người khác) - không qua %ProgramData%\TsuMIND, vì người dùng thường có thể tạo trước thư mục đó và làm
// chủ nó. ACL riêng, không kế thừa: SYSTEM + Administrators toàn quyền, người dùng chỉ đọc/chạy; chủ sở hữu là nhóm
// Administrators, và mục OWNER RIGHTS bỏ quyền ngầm định (WRITE_DAC) của người tạo trên tệp trong đó.

using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;

namespace TsuFiles.Setup.Platform;

[SupportedOSPlatform("windows")]
internal static class AdminOnlyFolder
{
    private static SecurityIdentifier Sid(WellKnownSidType type) => new(type, null);

    /// <summary>The folder's security: inherited by everything created in it.</summary>
    public static DirectorySecurity Security()
    {
        const InheritanceFlags all = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
        var security = new DirectorySecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        security.SetOwner(Sid(WellKnownSidType.BuiltinAdministratorsSid));
        foreach (var admin in new[] { WellKnownSidType.LocalSystemSid, WellKnownSidType.BuiltinAdministratorsSid })
            security.AddAccessRule(new FileSystemAccessRule(Sid(admin), FileSystemRights.FullControl, all, PropagationFlags.None, AccessControlType.Allow));
        // The owner of a file in it gets only this, not the implicit right to change its permissions.
        security.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier("S-1-3-4"), FileSystemRights.ReadAndExecute, all,
            PropagationFlags.None, AccessControlType.Allow));
        security.AddAccessRule(new FileSystemAccessRule(Sid(WellKnownSidType.BuiltinUsersSid), FileSystemRights.ReadAndExecute, all,
            PropagationFlags.None, AccessControlType.Allow));
        return security;
    }

    /// <summary>
    /// Creates <paramref name="parent"/>\<paramref name="prefix"/>&lt;GUID&gt; with <see cref="Security"/>. Needs administrator
    /// rights (the owner is the Administrators group). Throws when the folder could not be made new.
    /// </summary>
    public static string Create(string parent, string prefix)
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            var path = Path.Combine(parent, $"{prefix}{Guid.NewGuid():N}");
            if (Directory.Exists(path) || File.Exists(path))
                continue;
            var folder = new DirectoryInfo(path);
            // Creates with this security in one step (no moment with the parent's permissions). A folder someone else made
            // in between (Create then does nothing) fails the checks below: INSTALL_LOCATIONS.md mục 1B điểm 5.
            folder.Create(Security());
            folder.Refresh();
            if ((folder.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException($"{path} is a link");
            if (!IsAdministrators(folder.GetAccessControl().GetOwner(typeof(SecurityIdentifier))))
                throw new IOException($"{path} is not ours");
            if (folder.EnumerateFileSystemInfos().Any())
                throw new IOException($"{path} is not new");
            return path;
        }
        throw new IOException($"Could not create a new folder in {parent}");
    }

    /// <summary>Owned by the Administrators group or SYSTEM: not by an account without administrator rights.</summary>
    public static bool IsAdministrators(IdentityReference? owner) =>
        owner is not null && (owner.Equals(Sid(WellKnownSidType.BuiltinAdministratorsSid)) || owner.Equals(Sid(WellKnownSidType.LocalSystemSid)));

    /// <summary>Makes the Administrators group the owner of <paramref name="file"/> (one copied into the folder).</summary>
    public static void OwnByAdministrators(string file)
    {
        var info = new FileInfo(file);
        var security = info.GetAccessControl();
        security.SetOwner(Sid(WellKnownSidType.BuiltinAdministratorsSid));
        info.SetAccessControl(security);
    }
}
