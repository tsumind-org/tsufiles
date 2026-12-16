// Removes TsuFiles:
//  1. "TsuFiles.exe --uninstall-cleanup", as the signed-in user: TsuFiles quits and removes what it registered for that user
//     (Explorer menu entries, the Send To shortcut, the startup entry, the Windows 11 package) and the engines it
//     downloaded;
//  2. ends the programs of uninstall.json that still run (never anything else: a folder chosen by the user may hold
//     other programs), removes the Explorer menu package if it is still there; a TsuFiles that can't be ended stops the
//     uninstall here, before anything is deleted;
//  3. removes the shortcuts, the PATH entry, the files of uninstall.json, the install folder and the uninstall entry;
//  4. deletes the settings (%APPDATA%\TsuMIND\TsuFiles) only when the user asked for it: by default they stay for a reinstall.
// A file Windows keeps in use (FileeExplorerMenu.dll loaded by Explorer, the running uninstall.exe) is moved out of
// the folder into the trash folder and deleted at the next restart, so the folder itself goes now. With the trash on
// another volume it is renamed in place; without administrator rights Windows won't delete that one at the restart, so
// the user is told it stays. A file that can't even be renamed keeps the uninstall entry, uninstall.json and
// uninstall.exe, and the uninstall fails: TsuFiles stays listed in Apps and can be uninstalled again, rather than left
// behind without a way to remove it. Before that, about two seconds in all go to waiting for a security scan, which
// holds a file for a moment and likes a program's files just when they are being removed.

using TsuFiles.Setup.Platform;

namespace TsuFiles.Setup.Installation;

public sealed class Uninstaller(SetupContext context)
{
    private ISetupRegistry Registry => context.Registry;
    private ISetupSystem System => context.System;
    private SetupLog Log => context.Log;

    /// <summary>TsuFiles's cleanup also removes the Explorer menu package through PowerShell, which takes a while.</summary>
    public static TimeSpan CleanupTimeout { get; } = TimeSpan.FromSeconds(90);

    /// <summary>How long a program may still be listed after it was ended.</summary>
    private static readonly TimeSpan EndTimeout = TimeSpan.FromSeconds(3);

    /// <summary>
    /// Tries left for locked files, for the whole uninstall and not per file: however many are locked, the wait stays
    /// <see cref="LockWait"/> times this many.
    /// </summary>
    private int _lockAttempts = 8;

    private static readonly TimeSpan LockWait = TimeSpan.FromMilliseconds(250);

    /// <summary>Files and folders in (or being) the install folder that go neither now nor at the next restart.</summary>
    private readonly List<string> _kept = [];

    /// <summary>Files moved into the trash folder that Windows won't delete at the next restart.</summary>
    private readonly List<string> _keptInTrash = [];

    /// <summary>
    /// After <see cref="Run"/>: TsuFiles's own cleanup never finished, so the signed-in user may still have its Explorer menu
    /// entries, its startup entry (when it isn't in this account's registry) and downloaded engines.
    /// </summary>
    public bool CleanupFailed { get; private set; }

    /// <summary>
    /// After <see cref="Run"/>: where files or folders stay for the user to delete (the install folder, the trash folder,
    /// or both), because they could be neither deleted now nor scheduled for the next restart; else null.
    /// </summary>
    public string? FilesLeftIn { get; private set; }

    /// <param name="trash">A folder outside the install folder (same volume if possible) for files still in use.</param>
    /// <param name="releaseUninstaller">
    /// Called when only uninstall.exe and the folder are left: the uninstaller that started this one from the install
    /// folder is told it worked and ends, so its uninstall.exe can be deleted (a single-file program loads parts of
    /// itself from its file while it runs: that file must not move away under it).
    /// </param>
    /// <returns>Files and folders that are deleted at the next restart.</returns>
    /// <exception cref="SetupException">TsuFiles keeps running or files can't be removed; the uninstall entry stays.</exception>
    public IReadOnlyList<string> Run(string folder, InstallRecord record, bool deleteSettings, string trash,
        IProgress<SetupProgress>? progress = null, Action? releaseUninstaller = null)
    {
        folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        Log.Info($"Uninstalling TsuFiles {record.Version} from {folder} ({record.Scope}); delete settings: {deleteSettings}");
        var later = new List<string>();
        var stuck = new List<string>();
        progress?.Report(new SetupProgress(SetupStep.Closing, 0));

        var exe = SetupNames.AppExeIn(folder);
        // Gone already when an earlier try ended in files that stayed: that one ran the cleanup, so nothing failed.
        var hasExe = File.Exists(exe);
        var cleaned = !hasExe || RunCleanup(exe);
        foreach (var program in ProgramsLeftIn(folder, record))
        {
            Log.Info($"Ending {program.Path} ({program.Id})");
            System.Kill(program.Id);
        }
        // From here on a TsuFiles would run on from the trash folder, and offer updates, with nothing left to remove it.
        if (StaysRunning(folder, record))
            throw new SetupException("installer.uninstall.still_running", $"TsuFiles could not be ended and still runs from {folder}");
        progress?.Report(new SetupProgress(SetupStep.Removing, 0.3));
        if (System.ExplorerMenuSupported)
            System.UnregisterExplorerMenu();

        // A TsuFiles that didn't quit gives up before it cleans up. It has been ended now.
        if (!cleaned)
            cleaned = RunCleanup(exe);
        if (!cleaned)
            Log.Warn("TsuFiles's cleanup did not finish: what it registered for the user may stay");
        if (!cleaned || !hasExe)
            RemoveStartupEntry(folder);
        CleanupFailed = !cleaned;

        var hive = PreviousInstall.HiveOf(record.Scope);
        foreach (var shortcut in new[] { context.Paths.StartMenu(record.Scope), context.Paths.Desktop(record.Scope) })
        {
            DeleteFile(Path.Combine(shortcut, SetupNames.ShortcutName), trash, later, stuck);
            foreach (var legacy in SetupNames.LegacyShortcutNames) // TsuFiles
                DeleteFile(Path.Combine(shortcut, legacy), trash, later, stuck);
        }
        // TsuFiles (Phase CN2a): Start menu\TsuMIND\TsuFiles.lnk, and the TsuMIND folder when nothing else is in it.
        var vendorShortcut = Path.Combine(context.Paths.VendorStartMenu(record.Scope), SetupNames.ShortcutName);
        DeleteFile(vendorShortcut, trash, later, stuck);
        FileSwap.RemoveEmptyVendorFolder(vendorShortcut);
        if (PathVariable.Set(Registry, record.Scope, Path.Combine(folder, SetupNames.CliFolder), present: false))
        {
            System.BroadcastEnvironmentChange();
            Log.Info("Removed the tsufiles command from PATH");
        }

        progress?.Report(new SetupProgress(SetupStep.Removing, 0.5));
        var files = record.Files.Concat(SetupNames.InnoUninstallerFiles)
            .Where(f => !f.Equals(SetupNames.UninstallerExe, StringComparison.OrdinalIgnoreCase)
                        && !f.Equals(SetupNames.InstallRecordFile, StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        for (var i = 0; i < files.Count; i++)
        {
            DeleteFile(Path.Combine(folder, files[i]), trash, later, stuck);
            progress?.Report(new SetupProgress(SetupStep.Removing, 0.5 + 0.4 * (i + 1) / files.Count));
        }
        GiveUpOnLockedFiles(stuck, trash, later);
        // Left by an interrupted Setup, and FileeExplorerMenu.dll copies an update moved aside.
        if (Directory.Exists(folder))
        {
            foreach (var work in Directory.EnumerateDirectories(folder, FileSwap.WorkFolderPrefix + "*"))
                FileSwap.DeleteTree(work, System, Log);
        }

        // Uninstalling again needs the list and the entry, so these go only when nothing stayed behind.
        if (stuck.Count == 0 && !DeleteRecord(folder))
        {
            stuck.Add(InstallRecord.PathIn(folder));
            WaitForLockedFiles(stuck, _ => DeleteRecord(folder));
        }
        if (stuck.Count > 0)
        {
            Log.Error($"Could not remove: {string.Join(", ", stuck)}");
            throw new SetupException("installer.uninstall.files_left", $"Could not remove {stuck.Count} files of TsuFiles", folder);
        }
        Registry.DeleteKey(hive, SetupNames.UninstallKey);
        progress?.Report(new SetupProgress(SetupStep.Removing, 0.95));
        if (deleteSettings)
        {
            // TsuFiles (CN2b): cả bản 2.4.1 ứng dụng giữ lại khi chép sang TsuMIND\TsuFiles, và nhật ký.
            foreach (var data in new[] { context.Paths.SettingsFolder, context.Paths.LegacySettingsFolder, context.Paths.LogsFolder })
            {
                Log.Info($"Deleting the settings in {data}");
                FileSwap.DeleteTree(data, System, Log, userFolder: true);
            }
            RemoveEmptyPublisherFolders(context.Paths, Log);
        }

        releaseUninstaller?.Invoke();
        DeleteFile(Path.Combine(folder, SetupNames.UninstallerExe), trash, later, stuck);
        GiveUpOnLockedFiles(stuck, trash, later);
        FileSwap.RemoveEmptyFolders(folder);
        try
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Something that isn't TsuFiles's is still in it (a folder the user chose), or a file is in use.
            Log.Warn($"{folder} stays: {ex.Message}");
            DeleteFolderAtRestart(folder, later);
        }
        FileSwap.RemoveEmptyVendorFolder(folder); // TsuFiles (Phase CN2a): <Programs>\TsuMIND
        if (_kept.Count + _keptInTrash.Count > 0)
        {
            Log.Warn($"Stay until they are deleted by hand: {string.Join(", ", _kept.Concat(_keptInTrash))}");
            string?[] places = [_kept.Count > 0 ? folder : null, _keptInTrash.Count > 0 ? trash : null];
            FilesLeftIn = string.Join(", ", places.OfType<string>());
        }
        progress?.Report(new SetupProgress(SetupStep.Removing, 1));
        Log.Info("Uninstalled");
        return later;
    }

    private bool RunCleanup(string exe)
    {
        var code = System.RunAsSignedInUser(exe, "--uninstall-cleanup", CleanupTimeout);
        Log.Info($"TsuFiles --uninstall-cleanup: exit code {code}");
        return code == 0;
    }

    /// <summary>
    /// The programs of uninstall.json that run: anything else in the folder isn't TsuFiles's to end. Not the uninstaller that
    /// started this one either: it waits for this one and ends by itself.
    /// </summary>
    private List<RunningProgram> ProgramsLeftIn(string folder, InstallRecord record)
    {
        var ours = record.Files
            .Where(f => !f.Equals(SetupNames.UninstallerExe, StringComparison.OrdinalIgnoreCase))
            .Select(f => Path.GetFullPath(Path.Combine(folder, f)))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return System.ProgramsIn(folder).Where(p => p.Id != Environment.ProcessId && ours.Contains(p.Path)).ToList();
    }

    /// <summary>
    /// Whether TsuFiles still runs after it was ended: it can't be ended, or an elevated uninstaller may not look at another
    /// account's TsuFiles. Without administrator rights every other account's is out of sight, but a per-user folder
    /// isn't theirs to run from. Looks at processes, not at whether TsuFiles.exe is in use: Explorer showing its icon, or
    /// Apps in Settings, holds it just the same.
    /// </summary>
    private bool StaysRunning(string folder, InstallRecord record)
    {
        var deadline = DateTime.UtcNow + EndTimeout;
        while (true)
        {
            var left = ProgramsLeftIn(folder, record);
            var unseen = record.Scope == InstallScope.Machine && System.RunsOutOfSight(Path.GetFileNameWithoutExtension(SetupNames.AppExeIn(folder)));
            if (left.Count == 0 && !unseen)
                return false;
            if (DateTime.UtcNow >= deadline)
            {
                Log.Error(left.Count > 0
                    ? $"Still running: {string.Join(", ", left.Select(p => p.Path))}"
                    : "Still running: a TsuFiles this program may not look at");
                return true;
            }
            Thread.Sleep(250);
        }
    }

    /// <summary>TsuFiles's startup entry in this account's registry, if it starts the TsuFiles in this folder (not a portable copy).</summary>
    private void RemoveStartupEntry(string folder)
    {
        foreach (var name in new[] { SetupNames.AppName, SetupNames.LegacyAppName })
        {
            var command = Registry.Get(Hive.CurrentUser, SetupNames.RunKey, name)?.Text;
            if (command is null || !command.Contains(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                continue;
            Registry.DeleteValue(Hive.CurrentUser, SetupNames.RunKey, name);
            Log.Info($"Removed the startup entry {name}");
        }
    }

    /// <summary>
    /// Deletes uninstall.json, or leaves it as it is: never at the next restart or under another name, because uninstalling
    /// again after that restart can't do without it.
    /// </summary>
    private bool DeleteRecord(string folder)
    {
        var path = InstallRecord.PathIn(folder);
        try
        {
            if (File.Exists(path))
            {
                File.SetAttributes(path, FileAttributes.Normal);
                File.Delete(path);
            }
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Info($"Locked: {path} ({ex.Message})");
            return false;
        }
    }

    /// <summary>Tries the files in <paramref name="stuck"/> again while tries are left; those that went leave the list.</summary>
    private void WaitForLockedFiles(List<string> stuck, Func<string, bool> remove)
    {
        while (stuck.Count > 0 && _lockAttempts > 0)
        {
            _lockAttempts--;
            Thread.Sleep(LockWait);
            stuck.RemoveAll(path => remove(path));
        }
    }

    /// <summary>
    /// After waiting for them, what is left in <paramref name="stuck"/> counts as left. Windows may still delete those
    /// at the next restart; uninstalling again then finds them gone.
    /// </summary>
    private void GiveUpOnLockedFiles(List<string> stuck, string trash, List<string> later)
    {
        WaitForLockedFiles(stuck, path => RemoveFile(path, trash, later));
        foreach (var path in stuck)
        {
            Log.Warn($"Still locked: {path}");
            (System.DeleteAtRestart(path) ? later : _kept).Add(path);
        }
    }

    /// <summary>Removes a file (see <see cref="RemoveFile"/>); one that can't even be renamed goes on the <paramref name="stuck"/> list.</summary>
    private void DeleteFile(string path, string trash, List<string> later, List<string> stuck)
    {
        if (!RemoveFile(path, trash, later))
        {
            Log.Info($"Locked: {path}");
            stuck.Add(path);
        }
    }

    /// <summary>
    /// Deletes a file; one in use is moved into <paramref name="trash"/> (or renamed in place) and deleted at the next
    /// restart. False when it can't even be renamed: it is still there under its own name. One that Windows won't delete
    /// at the restart (it takes administrator rights, and a path no standard account can swap) stays, in the trash folder
    /// or under its new name; nothing runs it now and uninstalling again wouldn't know it: the user is told.
    /// </summary>
    private bool RemoveFile(string path, string trash, List<string> later)
    {
        if (!File.Exists(path))
            return true;
        try
        {
            File.SetAttributes(path, FileAttributes.Normal);
            File.Delete(path);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Info($"In use: {path} ({ex.Message})");
        }
        var aside = Path.Combine(trash, $"{Guid.NewGuid():N}-{Path.GetFileName(path)}");
        var left = !MoveToTrash(path, aside, trash);
        if (left)
        {
            // Another volume: renaming works only on the same one. Stay in the folder under another name.
            aside = path + "." + Guid.NewGuid().ToString("N")[..8] + ".old";
            try
            {
                File.Move(path, aside);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return false;
            }
        }
        (System.DeleteAtRestart(aside) ? later : left ? _kept : _keptInTrash).Add(aside);
        return true;
    }

    private static bool MoveToTrash(string path, string aside, string trash)
    {
        // Across volumes File.Move copies, and when it can't then delete the original it still succeeds, with the file
        // where it was. Trying again would copy all of it each time.
        if (!string.Equals(Path.GetPathRoot(path), Path.GetPathRoot(trash), StringComparison.OrdinalIgnoreCase))
            return false;
        try
        {
            Directory.CreateDirectory(trash);
            File.Move(path, aside);
            return !File.Exists(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// The folder and the ones in it go after the files that are deleted at the next restart. Anything else in them
    /// (the user's own files) keeps them.
    /// </summary>
    /// <summary>
    /// TsuFiles (CN2b): bỏ các thư mục cha đã trống của dữ liệu (TsuMIND\TsuFiles\Data, TsuMIND\TsuFiles, TsuMIND) ở
    /// AppData và LocalAppData. Thư mục TsuMIND còn sản phẩm khác thì ở lại.
    /// </summary>
    private static void RemoveEmptyPublisherFolders(SetupPaths paths, SetupLog log)
    {
        var folders = new[]
        {
            Path.GetDirectoryName(paths.EnginesFolder)!, Path.GetDirectoryName(paths.LogsFolder)!,
            Path.GetDirectoryName(paths.SettingsFolder)!, Path.GetDirectoryName(Path.GetDirectoryName(paths.LogsFolder)!)!,
        };
        foreach (var folder in folders)
        {
            try
            {
                if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any())
                    FileSwap.DeleteUserFile(folder, log); // thư mục của người dùng: không đi qua liên kết (SEC-UP)
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Còn bị giữ: để lại thư mục trống.
            }
        }
    }

    private void DeleteFolderAtRestart(string folder, List<string> later)
    {
        if (!Directory.Exists(folder) || Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
                .Any(f => !later.Contains(f, StringComparer.OrdinalIgnoreCase)))
            return;
        foreach (var dir in Directory.EnumerateDirectories(folder, "*", SearchOption.AllDirectories)
                     .OrderByDescending(d => d.Length).Append(folder))
        {
            (System.DeleteAtRestart(dir) ? later : _kept).Add(dir);
        }
    }
}
