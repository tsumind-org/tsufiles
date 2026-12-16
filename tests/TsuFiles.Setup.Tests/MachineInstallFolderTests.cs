using System.Security.AccessControl;
using System.Security.Principal;
using TsuFiles.Setup.Installation;
using TsuFiles.Setup.Platform;

namespace TsuFiles.Setup.Tests;

/// <summary>
/// TsuFiles (Phase SEC-GO): a per-machine install lives where only administrators can change it, and an elevated Setup writes no
/// file in the user's folders with its own rights.
/// </summary>
public class MachineInstallFolderTests
{
    [Fact]
    public void A_new_per_machine_install_checks_and_protects_its_folder()
    {
        using var bench = new SetupBench();
        var result = bench.Install();
        Assert.True(result.Succeeded, result.Error?.ToString());
        Assert.Equal(
            [$"check-machine-folder {bench.InstallFolder}", $"secure-machine-folder {bench.InstallFolder} new"],
            bench.System.Calls.Where(c => c.Contains("machine-folder", StringComparison.Ordinal)));
    }

    [Fact]
    public void An_update_is_never_refused_but_protects_its_folder()
    {
        using var bench = new SetupBench();
        Assert.True(bench.Install().Succeeded);
        bench.System.Calls.Clear();
        bench.System.MachineFolderError = new SetupException("installer.error.machine_folder", "no", "x");
        var result = bench.Install();
        Assert.True(result.Succeeded, result.Error?.ToString());
        Assert.Equal([$"secure-machine-folder {bench.InstallFolder} update"],
            bench.System.Calls.Where(c => c.Contains("machine-folder", StringComparison.Ordinal)));
    }

    [Fact]
    public void A_refused_folder_changes_nothing()
    {
        using var bench = new SetupBench();
        bench.System.MachineFolderError = new SetupException("installer.error.machine_folder", "no", bench.InstallFolder);
        var result = bench.Install();
        Assert.Same(bench.System.MachineFolderError, result.Error);
        Assert.False(result.RolledBack);
        Assert.False(Directory.Exists(bench.InstallFolder));
    }

    [Fact]
    public void Only_a_folder_with_nothing_else_in_it_gets_new_permissions()
    {
        string[] own = ["TsuFiles.exe", @"cli\tsufiles.exe", "licenses/LICENSE.txt"];
        Assert.Null(InstalledFiles.Foreign(["tsufiles.exe", "cli", "licenses", "uninstall.exe", "~setup-1234abcd", SetupNames.InstallRecordFile], own));
        Assert.Equal("anh-gia-dinh", InstalledFiles.Foreign(["cli", "anh-gia-dinh"], own));
    }

    // The root of a data drive as Windows formats it, a folder made there, Program Files (simplified).
    [Theory]
    [InlineData("O:BAG:SYD:PAI(A;OICI;FA;;;BA)(A;OICI;FA;;;SY)(A;;LC;;;AU)(A;OICIIO;SDGXGWGR;;;AU)(A;OICI;0x1200a9;;;BU)", true)]
    [InlineData("O:BAG:SYD:AI(A;OICI;FA;;;BA)(A;OICI;FA;;;SY)(A;OICI;0x1301bf;;;AU)(A;OICI;0x1200a9;;;BU)", false)]
    [InlineData("O:S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464G:SYD:PAI(A;;FA;;;S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464)(A;;0x1301bf;;;SY)(A;OICIIO;GA;;;SY)(A;;0x1301bf;;;BA)(A;;0x1200a9;;;BU)(A;OICIIO;GA;;;CO)", true)]
    [InlineData("O:S-1-5-21-1-2-3-1001G:SYD:PAI(A;OICI;FA;;;BA)(A;OICI;FA;;;SY)", false)] // the owner can change the permissions
    [InlineData("O:BAG:SYD:PAI(A;OICI;FA;;;WD)", false)]
    [InlineData("O:BAG:SYD:PAI(A;;GA;;;BU)", false)]
    public void Knows_which_folders_standard_accounts_can_replace(string sddl, bool safe)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows permissions.");
        if (!OperatingSystem.IsWindows())
            return;
        var security = new DirectorySecurity();
        security.SetSecurityDescriptorSddlForm(sddl);
        Assert.Equal(safe, MachineInstallFolder.Weakness(security, FileSystemRights.Delete | FileSystemRights.DeleteSubdirectoriesAndFiles
            | FileSystemRights.ChangePermissions | FileSystemRights.TakeOwnership) is null);
    }

    [Fact]
    public void Its_own_permissions_are_safe_to_write_rights_too()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows permissions.");
        if (!OperatingSystem.IsWindows())
            return;
        Assert.Null(MachineInstallFolder.Weakness(AdminOnlyFolder.Security(), FileSystemRights.Write | FileSystemRights.Delete
            | FileSystemRights.ChangePermissions | FileSystemRights.TakeOwnership));
    }

    [Fact]
    public void Nothing_a_standard_account_can_swap_is_deleted_at_the_next_restart()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows permissions.");
        if (!OperatingSystem.IsWindows())
            return;
        using var temp = new TempFolder();
        var file = temp.Write(@"apps\TsuFiles\~setup-1234abcd\a.txt");

        Assert.False(MachineInstallFolder.SafeToDeleteByPath(file));
        Assert.False(MachineInstallFolder.SafeToDeleteByPath(Path.GetDirectoryName(file)!));
        Assert.True(MachineInstallFolder.SafeToDeleteByPath(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "TsuFiles", "a.txt")));
        Assert.True(MachineInstallFolder.SafeToDeleteByPath(Path.Combine(Environment.SystemDirectory, "kernel32.dll")));
    }

    // FILE_WRITE_ATTRIBUTES alone can set a reparse point; read and execute can't.
    [Theory]
    [InlineData("O:BAG:SYD:PAI(A;;FA;;;BA)(A;;FA;;;SY)(A;;0x100;;;BU)", false)]
    [InlineData("O:BAG:SYD:PAI(A;;FA;;;BA)(A;;FA;;;SY)(A;;0x1200a9;;;BU)", true)]
    public void Knows_which_folders_standard_accounts_can_turn_into_a_link(string sddl, bool safe)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows permissions.");
        if (!OperatingSystem.IsWindows())
            return;
        var security = new DirectorySecurity();
        security.SetSecurityDescriptorSddlForm(sddl);
        Assert.Equal(safe, MachineInstallFolder.Weakness(security, MachineInstallFolder.LinkRights) is null);
    }

    [Fact]
    public void A_path_that_is_no_path_is_not_deleted_at_the_next_restart()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows permissions.");
        if (!OperatingSystem.IsWindows())
            return;
        Assert.False(MachineInstallFolder.SafeToDeleteByPath(""));
        Assert.False(MachineInstallFolder.SafeToDeleteByPath("C:\\a\0b"));
    }

    [Fact]
    public void A_folder_of_the_user_is_refused()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows permissions.");
        if (!OperatingSystem.IsWindows())
            return;
        using var temp = new TempFolder();
        var users = new DirectoryInfo(Path.Combine(temp.Path, "apps"));
        users.Create();
        var security = users.GetAccessControl();
        security.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.AuthenticatedUserSid, null), FileSystemRights.Modify,
            InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
        users.SetAccessControl(security);
        var folder = Path.Combine(users.FullName, "TsuFiles");
        SetupException? error = null;
        try
        {
            MachineInstallFolder.Check(folder, new SetupLog(null));
        }
        catch (SetupException ex)
        {
            error = ex;
        }
        Assert.NotNull(error);
        Assert.Equal("installer.error.machine_folder", error.TextKey);
        Assert.Equal([folder], error.Arguments);
        Assert.False(Directory.Exists(folder));
        // Program Files is safe already: not looked at.
        MachineInstallFolder.Check(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "TsuMIND", "TsuFiles"), new SetupLog(null));
    }

    [Theory]
    [InlineData(false, new string[0], SetupLogPlace.Own)]
    [InlineData(false, new[] { "/LOG=x.log", "/USERLOG" }, SetupLogPlace.Own)]
    [InlineData(true, new string[0], SetupLogPlace.AdminFolder)]
    [InlineData(true, new[] { "/LOG=x.log" }, SetupLogPlace.Own)]
    [InlineData(true, new[] { "/LOG=x.log", "/USERLOG" }, SetupLogPlace.AsSignedInUser)]
    [InlineData(true, new[] { "/SANDBOX=x" }, SetupLogPlace.Own)]
    public void An_elevated_Setup_does_not_write_in_the_users_folders_with_its_rights(bool elevated, string[] args, SetupLogPlace expected) =>
        Assert.Equal(expected, SetupLog.PlanFor(SetupOptions.Parse(args), elevated));

    [Fact]
    public void The_log_passes_on_whose_file_it_is()
    {
        Assert.Equal(["/LOG=x.log", "/USERLOG"], new SetupLog("x.log").Arguments(asSignedInUser: true));
        Assert.Equal(["/LOG=x.log"], new SetupLog("x.log").Arguments(asSignedInUser: false));
        Assert.Equal(["/LOG=x.log", "/USERLOG"], new SetupLog("x.log", _ => false).Arguments(asSignedInUser: false));
        Assert.Empty(new SetupLog(null).Arguments(asSignedInUser: true));
    }

    [Fact]
    public void Lines_go_through_the_other_rights_or_stay_in_memory()
    {
        using var temp = new TempFolder();
        var file = Path.Combine(temp.Path, "a.log");
        var allowed = false;
        var log = new SetupLog(file, write =>
        {
            if (allowed)
                write();
            return allowed;
        });
        log.Info("first");
        Assert.False(File.Exists(file));
        allowed = true;
        log.Info("second");
        Assert.Contains("second", Assert.Single(File.ReadAllLines(file)), StringComparison.Ordinal);
        Assert.Equal(2, log.Lines.Count);
    }
}
