using System.Security.AccessControl;
using System.Security.Principal;
using TsuFiles.Setup.Installation;
using TsuFiles.Setup.Platform;

namespace TsuFiles.Setup.Tests;

/// <summary>TsuFiles (LO-0040, INSTALL_LOCATIONS.md mục 1B): a per-machine uninstall never asks for administrator rights for a file the user can write to.</summary>
public class UninstallPlanTests
{
    private static readonly string Root = OperatingSystem.IsWindows() ? @"C:\" : "/";
    private static readonly string Folder = Path.Combine(Root, "Program Files", "TsuMIND", "TsuFiles");
    private static readonly string InFolder = Path.Combine(Folder, SetupNames.UninstallerExe);
    private static readonly string UserTemp = Path.Combine(Root, "Users", "an", "AppData", "Local", "Temp");
    private static readonly string LocalAppData = Path.Combine(Root, "Users", "an", "AppData", "Local");
    private static readonly string CopyInTemp = Path.Combine(UserTemp, UninstallPlan.CopyFolderPrefix + "0123", SetupNames.UninstallerExe);

    private static SetupPaths RealLike() => new(
        Path.Combine(Root, "Program Files"), Path.Combine(LocalAppData, "Programs"), "sm", "usm", "cd", "ud",
        Path.Combine(Root, "Users", "an", "AppData", "Roaming"), LocalAppData, UserTemp, "sys", Path.Combine(Root, "ProgramData"));

    private static bool IsUnder(string path, string folder) =>
        Path.GetFullPath(path).StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)) + Path.DirectorySeparatorChar,
            StringComparison.OrdinalIgnoreCase);

    [Theory]
    [MemberData(nameof(Unelevated))]
    public void Per_machine_without_rights_elevates_only_the_uninstaller_in_the_install_folder(string exe)
    {
        var step = UninstallPlan.Next(exe, Folder, InstallScope.Machine, elevated: false, sandbox: false);
        Assert.Equal(UninstallStepKind.Elevate, step.Kind);
        Assert.Equal(InFolder, step.Elevate);
        Assert.False(IsUnder(step.Elevate!, UserTemp));
        Assert.False(IsUnder(step.Elevate!, LocalAppData));
    }

    public static TheoryData<string> Unelevated() => new() { InFolder, CopyInTemp };

    [Fact]
    public void Per_machine_with_rights_copies_into_a_folder_only_administrators_can_write_to()
    {
        var step = UninstallPlan.Next(InFolder, Folder, InstallScope.Machine, elevated: true, sandbox: false);
        Assert.Equal(UninstallStepKind.CopyToAdminFolder, step.Kind);
        var parent = UninstallPlan.CopyParent(step.Kind, RealLike());
        Assert.Equal(Path.Combine(Root, "ProgramData"), parent);
        Assert.False(IsUnder(parent, UserTemp));
        Assert.False(IsUnder(parent, LocalAppData));
    }

    [Fact]
    public void Per_user_and_sandbox_copy_into_temp_without_asking()
    {
        foreach (var (scope, sandbox) in new[] { (InstallScope.User, false), (InstallScope.Machine, true) })
        {
            var step = UninstallPlan.Next(InFolder, Folder, scope, elevated: false, sandbox);
            Assert.Equal(UninstallStepKind.CopyToUserTemp, step.Kind);
            Assert.Null(step.Elevate);
            Assert.Equal(UserTemp, UninstallPlan.CopyParent(step.Kind, RealLike()));
        }
    }

    [Fact]
    public void The_copy_uninstalls()
    {
        var copyInAdminFolder = Path.Combine(Root, "ProgramData", UninstallPlan.CopyFolderPrefix + "0123", SetupNames.UninstallerExe);
        Assert.Equal(UninstallStepKind.Uninstall, UninstallPlan.Next(copyInAdminFolder, Folder, InstallScope.Machine, elevated: true, sandbox: false).Kind);
        Assert.Equal(UninstallStepKind.Uninstall, UninstallPlan.Next(CopyInTemp, Folder, InstallScope.User, elevated: false, sandbox: false).Kind);
        Assert.True(UninstallPlan.IsCopyFolder(Path.GetDirectoryName(copyInAdminFolder)!));
        Assert.False(UninstallPlan.IsCopyFolder(Folder));
    }

    [Fact]
    public void The_admin_folder_gives_users_and_owners_no_write_access()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows permissions.");
        if (!OperatingSystem.IsWindows())
            return;
        var security = AdminOnlyFolder.Security();
        Assert.True(security.AreAccessRulesProtected);
        Assert.Equal(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), security.GetOwner(typeof(SecurityIdentifier)));
        const FileSystemRights write = FileSystemRights.WriteData | FileSystemRights.AppendData | FileSystemRights.Delete
            | FileSystemRights.ChangePermissions | FileSystemRights.TakeOwnership | FileSystemRights.WriteAttributes | FileSystemRights.DeleteSubdirectoriesAndFiles;
        var admins = new[]
        {
            new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null),
            new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null),
        };
        foreach (FileSystemAccessRule rule in security.GetAccessRules(true, true, typeof(SecurityIdentifier)))
        {
            Assert.Equal(AccessControlType.Allow, rule.AccessControlType);
            if (!admins.Contains(rule.IdentityReference))
                Assert.Equal((FileSystemRights)0, rule.FileSystemRights & write);
        }
    }

    [Fact]
    public void The_admin_folder_is_new_and_has_its_own_permissions()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows permissions.");
        if (!OperatingSystem.IsWindows())
            return;
        Assert.SkipUnless(NativeMethods.IsElevated(), "Needs administrator rights (owner Administrators).");
        using var temp = new TempFolder();
        var folder = AdminOnlyFolder.Create(temp.Path, UninstallPlan.CopyFolderPrefix);
        Assert.True(UninstallPlan.IsCopyFolder(folder));
        var security = new DirectoryInfo(folder).GetAccessControl();
        Assert.True(security.AreAccessRulesProtected);
        foreach (FileSystemAccessRule rule in security.GetAccessRules(true, true, typeof(SecurityIdentifier)))
            Assert.False(rule.IsInherited);
        Assert.True(AdminOnlyFolder.IsAdministrators(security.GetOwner(typeof(SecurityIdentifier))));
        Assert.False(AdminOnlyFolder.IsAdministrators(WindowsIdentity.GetCurrent().User));
        var file = Path.Combine(folder, SetupNames.UninstallerExe);
        File.WriteAllText(file, "x");
        AdminOnlyFolder.OwnByAdministrators(file);
        Assert.Equal(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null),
            new FileInfo(file).GetAccessControl().GetOwner(typeof(SecurityIdentifier)));
    }
}
