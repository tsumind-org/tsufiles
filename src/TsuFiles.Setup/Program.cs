// Entry point of Setup (tsudev-files-<version>-win-Setup.exe, which carries a payload) and of the uninstaller (uninstall.exe,
// the same program without one). SetupStart tells them apart, and from a Setup.exe whose download didn't finish.
//
// Rights: the program starts without administrator rights (asInvoker) and installs for this user unless told /ALLUSERS or
// an all-users TsuFiles is installed already (TsuFiles, Phase CN2a). An install for all users starts itself again
// with them (one UAC prompt) and waits; the elevated copy writes what to start at the end into a file, and this
// unelevated one starts TsuFiles as the signed-in user: TsuFiles must not run elevated (Windows blocks drag and drop from
// Explorer into elevated windows). The uninstaller first copies itself and runs from the copy, so the install folder can
// be deleted: to %TEMP% for a per-user install; for a per-machine one, the uninstall.exe in the install folder asks for
// administrator rights first and then copies itself into a folder only administrators can write to (LO-0040).

using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Avalonia;
using TsuFiles.Core.Settings;
using TsuFiles.Setup.Installation;
using TsuFiles.Setup.Payload;
using TsuFiles.Setup.Platform;
using TsuFiles.Setup.ViewModels;

namespace TsuFiles.Setup;

[System.Runtime.Versioning.SupportedOSPlatform("windows")]
internal static class Program
{
    private const int ExitOk = 0;
    private const int ExitInitFailed = 1;
    private const int ExitCancelled = 2;
    private const int ExitFailed = 4;

    /// <summary>Win32 ERROR_CANCELLED: the user declined the UAC prompt.</summary>
    private const int ErrorCancelled = 1223;

    [STAThread]
    public static int Main(string[] args)
    {
        if (!OperatingSystem.IsWindows())
            return ExitInitFailed;
        // Before anything loads a native library: Windows' own only from System32 (see NativeLibraries).
        NativeLibraries.Guard();
        // Never hold a folder Setup may delete (the install folder) as the current directory.
        Environment.CurrentDirectory = Environment.SystemDirectory;
        NativeMethods.QuietErrors();
        var options = SetupOptions.Parse(args);
        var exe = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "uninstall.exe");
        var sandbox = options.Sandbox is { } root ? Path.GetFullPath(root) : null;
        var paths = sandbox is null ? SetupPaths.Real() : SetupPaths.Sandbox(sandbox);
        Directory.CreateDirectory(paths.Temp);

        var start = SetupStart.Of(exe, options.Uninstall);
        var payload = start.Payload;
        var uninstall = start.Mode == StartMode.Uninstall;
        var log = OpenLog(options, paths, uninstall ? "TsuFiles-Uninstall" : "TsuFiles-Setup");
        log.Info($"{(uninstall ? "Uninstaller" : "Setup")} {SetupInfo.Version}{(payload is null ? "" : $" with TsuFiles {payload.Manifest.Version}")}: " +
                 $"{exe} {SetupOptions.Join(args)}; administrator: {NativeMethods.IsElevated()}; Windows {Environment.OSVersion.Version} " +
                 $"{RuntimeInformation.OSArchitecture}{(sandbox is null ? "" : $"; sandbox {sandbox}")}");
        foreach (var unknown in options.Unknown)
            log.Warn($"Unknown argument ignored: {unknown}");
        foreach (var ignored in options.Ignored)
            log.Info($"Accepted, changes nothing: {ignored}");
        foreach (var task in SetupTasks.UnknownNames(options.Tasks).Concat(SetupTasks.UnknownNames(options.MergeTasks)))
            log.Warn($"Unknown task ignored: {task}");

        // TsuFiles (ADR-0021, phiếu HD-0018): Setup luôn nói tiếng Việt - không theo ngôn ngữ Windows, /LANG= của script cũ
        // hay ngôn ngữ bản cài trước ghi lại; /LANG= vẫn nhận (không báo lỗi) nhưng không đổi gì.
        var texts = new SetupTexts(TsuFiles.Core.ForkDefaults.DefaultLanguage);
        try
        {
            if (!IsSupportedWindows())
            {
                log.Error("Windows is too old or not 64-bit");
                Tell(options, texts["installer.error.windows"], NativeMethods.MB_ICONERROR);
                return ExitInitFailed;
            }
            if (start.Mode == StartMode.Damaged)
            {
                log.Error($"Damaged payload: {start.Problem}");
                Tell(options, texts["installer.error.damaged"], NativeMethods.MB_ICONERROR);
                return ExitInitFailed;
            }
            if (start.Mode == StartMode.Incomplete)
            {
                log.Error($"Incomplete download: {start.Problem}");
                Tell(options, texts["installer.error.incomplete"], NativeMethods.MB_ICONERROR);
                return ExitInitFailed;
            }
            return uninstall
                ? Uninstall(args, options, exe, paths, sandbox, log, texts)
                : Install(args, options, exe, payload!, paths, sandbox, log, texts);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            log.Error($"Setup failed: {ex}");
            Tell(options, texts.Format("installer.error.unexpected", ex.Message), NativeMethods.MB_ICONERROR);
            return ExitFailed;
        }
        finally
        {
            payload?.Dispose();
            NativeLibraries.RemoveAfterExit(log);
        }
    }

    private static SetupLog OpenLog(SetupOptions options, SetupPaths paths, string prefix)
    {
        switch (SetupLog.PlanFor(options, NativeMethods.IsElevated()))
        {
            case SetupLogPlace.AsSignedInUser:
                return new SetupLog(options.LogFile, NativeMethods.TryAsShellUser);
            case SetupLogPlace.AdminFolder:
                try
                {
                    return new SetupLog(SetupLog.DefaultFile(AdminOnlyFolder.Create(paths.ProgramData, "TsuFiles-Log-"), prefix));
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
                {
                    var log = new SetupLog(null);
                    log.Warn($"No log file: {ex.Message}");
                    return log;
                }
            default:
                return new SetupLog(options.LogFile ?? SetupLog.DefaultFile(paths.Temp, prefix));
        }
    }

    /// <summary>Windows 10 1809 or later, 64-bit (x64, or ARM64 running x64 programs).</summary>
    private static bool IsSupportedWindows() =>
        Environment.OSVersion.Version.Build >= SetupNames.MinimumBuild
        && RuntimeInformation.OSArchitecture is Architecture.X64 or Architecture.Arm64;

    private static int Install(string[] args, SetupOptions options, string exe, SetupPayload payload, SetupPaths paths, string? sandbox,
        SetupLog log, SetupTexts texts)
    {
        var context = CreateContext(sandbox, paths, log);
        // TsuFiles (Phase CN2a): no /ALLUSERS or /CURRENTUSER: the installed TsuFiles's scope, else this user.
        var scope = options.Portable ? options.Scope ?? InstallScope.User : PreviousInstall.ScopeFor(context.Registry, options.Scope);
        if (options.Scope is null && !options.Portable)
            log.Info($"Scope: {(scope == InstallScope.Machine ? "all users (as the installed TsuFiles)" : "this user")}");
        if (!options.Portable && sandbox is null && scope == InstallScope.Machine && !NativeMethods.IsElevated())
        {
            payload.Dispose();
            // The elevated copy may be another account (its HKCU differs): it is told the scope rather than finding it.
            string[] elevatedArgs = options.Scope is null ? [.. args, "/ALLUSERS"] : args;
            return RunElevated(exe, elevatedArgs, paths, log, launchFile: Path.Combine(Path.GetTempPath(), $"TsuFiles-Setup-{Guid.NewGuid():N}.launch"));
        }

        var previous = options.Portable ? null : PreviousInstall.Find(context.Registry, scope);
        var folder = previous?.Folder
                     ?? (options.Directory is { } dir ? Path.GetFullPath(Environment.ExpandEnvironmentVariables(dir)) : null)
                     ?? (options.Portable ? Path.Combine(Path.GetDirectoryName(exe)!, TsuFiles.Core.ForkDefaults.DataFolderName) : paths.DefaultInstallFolder(scope));
        if (previous is not null && options.Directory is { } asked
            && !Path.GetFullPath(Environment.ExpandEnvironmentVariables(asked)).TrimEnd('\\').Equals(previous.Folder, StringComparison.OrdinalIgnoreCase))
            log.Warn($"/DIR={asked} ignored: TsuFiles is installed in {previous.Folder}, which an update keeps");

        var modernMenu = context.System.ExplorerMenuSupported && scope == InstallScope.Machine && !options.Portable;
        var tasks = previous is null
            ? SetupTasks.FromCommandLine(options.Tasks, options.MergeTasks)
            : UpdateTasks(previous.CurrentTasks(context.Registry, context.System, paths), options);
        if (!modernMenu)
            tasks = tasks with { ModernMenu = false };
        var marker = payload.Manifest.EngineMarker;
        var engines = previous is null
            ? payload.Manifest.Engines.Select(e => (e, EngineInstalled(e, paths, marker))).ToList()
            : [];
        var choices = new InstallChoices(folder, scope, tasks,
            engines.Where(e => e.e.Suggested && !e.Item2).Select(e => e.e.Id).ToList(),
            texts.Language,
            NoIcons: options.NoIcons, Portable: options.Portable, ForceClose: options.ForceCloseApplications);
        var runner = new SetupRunner(context, payload, previous);

        InstallResult? result;
        int exitCode;
        LaunchRequest? launch;
        if (options.Ui == SetupUi.VerySilent)
        {
            result = runner.Install(choices, new SyncProgress<SetupProgress>(_ => { }));
            exitCode = result.Succeeded ? ExitOk : ExitFailed;
            launch = UpdateRelaunch.Plan(result, silent: true, options.Relaunch);
        }
        else
        {
            var model = new SetupViewModel(texts, runner, payload.Manifest.Version, choices, previous, engines, modernMenu,
                payload.Manifest.TotalSize + payload.Offset)
            {
                LogFile = log.File,
            };
            RunWindow(model, texts, options.Ui == SetupUi.Silent, paths, log);
            result = model.Result;
            exitCode = model.ExitCode;
            launch = options.Ui == SetupUi.Silent ? UpdateRelaunch.Plan(result, silent: true, options.Relaunch) : model.Launch;
        }

        if (result is { Succeeded: false } failed && options.IsSilent)
        {
            Tell(options, SetupMessages.Error(texts, failed.Error!) + Environment.NewLine + Environment.NewLine + log.File, NativeMethods.MB_ICONERROR);
        }
        var (leaveMarker, reopen) = FailedUpdate.Plan(result, options.IsSilent, options.CanShowMessages);
        if (leaveMarker || reopen is not null)
        {
            // TsuFiles (CN2c-3): the update closed TsuFiles and failed. The version kept starts again; after the app's own
            // update (/VERYSILENT /SUPPRESSMSGBOXES), where nobody saw a message, it says so (UpdateService.CheckPendingFailure).
            var start = options.NoLaunch || sandbox is not null ? null : reopen;
            if (reopen is not null && start is null)
                log.Info($"Not starting the kept TsuFiles ({(sandbox is null ? "/NOLAUNCH" : "sandbox")}): {reopen.Executable} {reopen.Arguments}");
            // Elevated: the Setup that asked for administrator rights writes the marker and starts TsuFiles as the user.
            var handedOver = sandbox is null && options.LaunchFile is { } launchFile && HandOver(launchFile, start, leaveMarker, log);
            if (!handedOver)
            {
                if (leaveMarker && sandbox is null && NativeMethods.IsElevated())
                    log.Warn($"Running as administrator: no {UpdateFailureMarker.FileName} in the user's folder");
                else if (leaveMarker)
                    UpdateFailureMarker.Write(UpdateFailureMarker.FolderFor(paths, sandbox is null ? UserDataStore.OverrideDirectory : paths.SettingsFolder),
                        log.File, log);
                if (start is not null)
                    StartApp(start, launchFile: null, log);
            }
        }
        if (result is { Succeeded: true } && options.Ui == SetupUi.Silent)
        {
            // /SILENT shows its window anyway: say what doesn't work. (The top-level menu, like before, only in the log.)
            foreach (var warning in result.Warnings.OfType<RuntimeWarning>())
                Tell(options, SetupMessages.Warning(texts, warning), NativeMethods.MB_ICONWARNING);
        }
        if (result is { Succeeded: true } && launch is not null)
        {
            if (options.NoLaunch || sandbox is not null)
                log.Info($"Not starting TsuFiles ({(sandbox is null ? "/NOLAUNCH" : "sandbox")}): {launch.Executable} {launch.Arguments}");
            else
                StartApp(launch, options.LaunchFile, log);
        }
        log.Info($"Exit code {exitCode}");
        return exitCode;
    }

    /// <summary>An update keeps the current state; /TASKS and /MERGETASKS may still change the PATH entry and the desktop icon.</summary>
    private static SetupTasks UpdateTasks(SetupTasks current, SetupOptions options)
    {
        if (options.Tasks is null && options.MergeTasks is null)
            return current;
        var asked = options.Tasks is null
            ? SetupTasks.FromCommandLine(current.ToInnoString(), options.MergeTasks)
            : SetupTasks.FromCommandLine(options.Tasks, options.MergeTasks);
        return current with { Cli = asked.Cli, DesktopIcon = asked.DesktopIcon };
    }

    private static bool EngineInstalled(EngineOffer engine, SetupPaths paths, string marker) =>
        marker.Length > 0 && engine.MarkerFolders.Count > 0
        && (engine.MarkerFolders.All(folder => File.Exists(Path.Combine(paths.EnginesFolder, folder, marker)))
            // TsuFiles: bản trước chưa chuyển engine sang thư mục mới (ứng dụng chuyển ở lần chạy đầu).
            || paths.LegacyEnginesFolders.Any(legacy =>
                engine.MarkerFolders.All(folder => File.Exists(Path.Combine(legacy, folder, marker)))));

    private static int Uninstall(string[] args, SetupOptions options, string exe, SetupPaths paths, string? sandbox, SetupLog log, SetupTexts texts)
    {
        var folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(options.Directory ?? Path.GetDirectoryName(exe)!));
        var record = InstallRecord.Read(folder);
        if (record is null)
        {
            log.Error($"No {SetupNames.InstallRecordFile} in {folder}");
            Tell(options, texts.Format("installer.uninstall.not_installed", folder), NativeMethods.MB_ICONERROR);
            return ExitInitFailed;
        }
        var context = CreateContext(sandbox, paths, log, seeOtherAccounts: true);
        var exeFolder = Path.TrimEndingDirectorySeparator(Path.GetDirectoryName(exe)!);
        var step = UninstallPlan.Next(exe, folder, record.Scope, NativeMethods.IsElevated(), sandbox is not null);

        if (step.Kind == UninstallStepKind.Elevate)
        {
            // TsuFiles (LO-0040): administrator rights only for the uninstall.exe in the install folder, never for a copy in
            // a folder the user can write to. This process waits, so its file is in use until the copy releases it too.
            if (!File.Exists(step.Elevate))
            {
                log.Error($"No {step.Elevate}");
                Tell(options, texts.Format("installer.uninstall.not_installed", folder), NativeMethods.MB_ICONERROR);
                return ExitInitFailed;
            }
            var elevatedArgs = args.Where(a => !HasName(a, "/FIRSTPHASE"))
                .Append($"/FIRSTPHASE={Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture)}")
                .ToArray();
            return RunElevated(step.Elevate!, elevatedArgs, paths, log, launchFile: null);
        }

        // Phase 1: running from the install folder, which can't be deleted while this runs. Copy and wait.
        if (step.Kind is UninstallStepKind.CopyToUserTemp or UninstallStepKind.CopyToAdminFolder)
        {
            var parent = UninstallPlan.CopyParent(step.Kind, paths);
            string temp;
            if (step.Kind == UninstallStepKind.CopyToAdminFolder)
            {
                temp = AdminOnlyFolder.Create(parent, UninstallPlan.CopyFolderPrefix);
            }
            else
            {
                temp = Path.Combine(parent, $"{UninstallPlan.CopyFolderPrefix}{Guid.NewGuid():N}");
                Directory.CreateDirectory(temp);
            }
            var copy = Path.Combine(temp, SetupNames.UninstallerExe);
            File.Copy(exe, copy);
            if (step.Kind == UninstallStepKind.CopyToAdminFolder)
                AdminOnlyFolder.OwnByAdministrators(copy);
            // This one and the unelevated one that asked for administrator rights (if any) wait for the copy.
            var waiting = string.Join(',', options.FirstPhase.Prepend(Environment.ProcessId)
                .Select(id => id.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            var childArgs = args.Where(a => !HasName(a, "/DIR") && !HasName(a, "/LOG") && !HasName(a, "/USERLOG") && !HasName(a, "/UNINSTALL") && !HasName(a, "/FIRSTPHASE"))
                .Concat(["/UNINSTALL", $"/DIR={folder}", $"/FIRSTPHASE={waiting}"])
                .Concat(log.Arguments(asSignedInUser: false));
            log.Info($"Continuing from {copy}");
            // Waits for the copy, or for its word that only this uninstall.exe is left (it then deletes it). The copy has the
            // same rights as this process: started without asking.
            var released = Path.Combine(temp, ReleasedFile);
            var code = RunAndWait(copy, childArgs, elevated: false, log, until: () => File.Exists(released));
            if (code == ExitCancelled)
                TryDeleteFolder(temp);
            return code;
        }

        // Phase 2: from the copy.
        var fromTemp = UninstallPlan.IsCopyFolder(exeFolder);
        var trash = fromTemp ? Path.Combine(exeFolder, "trash")
            : sandbox is null && NativeMethods.IsElevated() ? AdminOnlyFolder.Create(paths.ProgramData, UninstallPlan.CopyFolderPrefix)
            : Path.Combine(paths.Temp, $"{UninstallPlan.CopyFolderPrefix}{Guid.NewGuid():N}");
        var runner = new SetupRunner(context, null, null, folder, record, trash)
        {
            ReleaseFirstPhase = options.FirstPhase.Count > 0 && fromTemp ? () => ReleaseFirstPhase(exeFolder, options.FirstPhase, log) : null,
        };
        int exitCode;
        if (options.Ui == SetupUi.VerySilent)
        {
            exitCode = runner.Uninstall(deleteSettings: false, new SyncProgress<SetupProgress>(_ => { })).Error is { } error
                ? Fail(error)
                : ExitOk;
        }
        else
        {
            var model = new SetupViewModel(texts, runner, record.Version, new InstallChoices(folder, record.Scope, SetupTasks.Defaults, [], texts.Language),
                null, [], false, 0, uninstall: true)
            {
                LogFile = log.File,
                SettingsFolder = paths.SettingsFolder,
            };
            RunWindow(model, texts, options.Ui == SetupUi.Silent, paths, log);
            exitCode = model.ExitCode;
            if (exitCode == 1 && options.IsSilent)
                Tell(options, model.ErrorText, NativeMethods.MB_ICONERROR);
        }
        // This copy and what was in use go once it has ended (and at the next restart, to be sure).
        CleanUpAfterExit(fromTemp ? exeFolder : trash, context.System, log);
        log.Info($"Exit code {exitCode}");
        return exitCode;

        int Fail(Exception error)
        {
            Tell(options, SetupMessages.Error(texts, error), NativeMethods.MB_ICONERROR);
            return ExitInitFailed;
        }
    }

    /// <summary>Written by the uninstaller's copy when only uninstall.exe is left (see <see cref="Uninstaller.Run"/>).</summary>
    private const string ReleasedFile = "released";

    /// <summary>Tells the uninstallers from the install folder that they may end, and waits until they have.</summary>
    private static void ReleaseFirstPhase(string temp, IReadOnlyList<int> processIds, SetupLog log)
    {
        // Opened before the word goes out, so an id isn't reused by another process meanwhile.
        var first = new List<Process>();
        foreach (var id in processIds)
        {
            try
            {
                first.Add(Process.GetProcessById(id));
            }
            catch (ArgumentException)
            {
                // Ended already.
            }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
            {
                log.Warn($"Could not see the uninstaller {id}: {ex.Message}");
            }
        }
        try
        {
            File.WriteAllText(Path.Combine(temp, ReleasedFile), "0");
            var until = DateTime.UtcNow + TimeSpan.FromSeconds(30);
            foreach (var process in first)
            {
                var left = until - DateTime.UtcNow;
                if (!process.WaitForExit(left > TimeSpan.Zero ? left : TimeSpan.Zero))
                    log.Warn($"The uninstaller {process.Id} did not end");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Win32Exception or InvalidOperationException)
        {
            log.Warn($"Could not release the first uninstaller: {ex.Message}");
        }
        finally
        {
            foreach (var process in first)
                process.Dispose();
        }
    }

    private static SetupContext CreateContext(string? sandbox, SetupPaths paths, SetupLog log, bool seeOtherAccounts = false)
    {
        if (sandbox is null)
            return new SetupContext(new WindowsRegistry(), new WindowsSetupSystem(log, seeOtherAccounts), paths, log);
        // The sandbox's registry is a JSON file; TsuFiles runs with its data in the sandbox.
        return new SetupContext(new MemoryRegistry(Path.Combine(sandbox, "registry.json")),
            new SandboxSetupSystem(log, paths.SettingsFolder), paths, log, Sandbox: true);
    }

    private static void RunWindow(SetupViewModel model, SetupTexts texts, bool silent, SetupPaths paths, SetupLog log)
    {
        // Skia and HarfBuzz: from a folder of this run's own, where only administrators can change them when this one
        // is elevated.
        NativeLibraries.Unpack(paths, NativeMethods.IsElevated(), log);
        App.Model = model;
        App.Texts = texts;
        App.Silent = silent;
        BuildAvaloniaApp().StartWithClassicDesktopLifetime([]);
    }

    /// <summary>
    /// Also used by the XAML previewer (the tests have their own, headless, builder). Software rendering: Setup's one
    /// small window doesn't need the GPU, and without ANGLE there is no av_libglesv2.dll to carry (see
    /// NativeLibraries). The redirection surface keeps the window's transparency.
    /// </summary>
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .With(new Win32PlatformOptions
            {
                RenderingMode = [Win32RenderingMode.Software],
                CompositionMode = [Win32CompositionMode.RedirectionSurface],
            })
            .LogToTrace();

    /// <summary>
    /// Starts this program again with administrator rights and waits. With <paramref name="launchFile"/>, starts what
    /// the elevated copy wrote into it afterwards, as the signed-in user.
    /// </summary>
    private static int RunElevated(string exe, string[] args, SetupPaths paths, SetupLog log, string? launchFile)
    {
        var childArgs = args.Where(a => !HasName(a, "/LAUNCHFILE") && !HasName(a, "/LOG") && !HasName(a, "/USERLOG"))
            .Concat(launchFile is null ? [] : [$"/LAUNCHFILE={launchFile}"])
            .Concat(log.Arguments(asSignedInUser: true));
        log.Info("Asking for administrator rights");
        var code = RunAndWait(exe, childArgs, elevated: true, log);
        if (launchFile is not null && File.Exists(launchFile))
        {
            try
            {
                var lines = File.ReadAllLines(launchFile);
                File.Delete(launchFile);
                // TsuFiles (CN2c-3): Filee.exe too (the kept 2.4.0-vn.* after a failed update), and the failed-update marker,
                // written here with the user's rights into the user's folder.
                var (launch, updateFailed) = FailedUpdate.ReadLaunchFile(lines);
                if (updateFailed)
                    UpdateFailureMarker.Write(UpdateFailureMarker.FolderFor(paths, UserDataStore.OverrideDirectory), log.File, log);
                if (launch is not null)
                    Start(launch, log);
                else if (lines.Length >= 1 && lines[0].Length > 0)
                    log.Warn($"Not starting what {launchFile} names");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                log.Warn($"Could not read {launchFile}: {ex.Message}");
            }
        }
        return code;
    }

    /// <param name="until">Stops waiting early when true (checked every 100 ms); the exit code is then 0.</param>
    private static int RunAndWait(string exe, IEnumerable<string> args, bool elevated, SetupLog log, Func<bool>? until = null)
    {
        var info = new ProcessStartInfo(exe, SetupOptions.Join(args))
        {
            UseShellExecute = true,
            WorkingDirectory = Environment.SystemDirectory,
        };
        if (elevated)
            info.Verb = "runas";
        try
        {
            using var child = Process.Start(info);
            if (child is null)
                return ExitInitFailed;
            while (!child.WaitForExit(100))
            {
                if (until?.Invoke() == true)
                {
                    log.Info($"{Path.GetFileName(exe)} is done with this one");
                    return ExitOk;
                }
            }
            log.Info($"{Path.GetFileName(exe)} ended with exit code {child.ExitCode}");
            return child.ExitCode;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == ErrorCancelled)
        {
            log.Info("Administrator rights declined");
            return ExitCancelled;
        }
        catch (Win32Exception ex)
        {
            log.Error($"Could not start {exe}: {ex.Message}");
            return ExitInitFailed;
        }
    }

    private static bool HasName(string arg, string name) =>
        arg.Equals(name, StringComparison.OrdinalIgnoreCase) || arg.StartsWith(name + "=", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// TsuFiles (SEC-GO): the launch file is in the user's %TEMP%, so the elevated Setup writes it with the user's rights, never
    /// its own (a link there would overwrite any file).
    /// </summary>
    private static void WriteLaunchFile(string launchFile, IReadOnlyList<string> lines)
    {
        void Write() => File.WriteAllLines(launchFile, lines);
        if (!NativeMethods.IsElevated())
        {
            Write();
        }
        else
        {
            var written = false;
            try
            {
                written = NativeMethods.TryAsShellUser(Write);
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.Security.SecurityException)
            {
                throw new IOException(ex.Message, ex);
            }
            if (!written)
                throw new IOException("There is no signed-in user to write it as.");
        }
    }

    /// <summary>TsuFiles (CN2c-3): the elevated Setup tells the one that started it what to do after a failed update.</summary>
    private static bool HandOver(string launchFile, LaunchRequest? launch, bool updateFailed, SetupLog log)
    {
        try
        {
            WriteLaunchFile(launchFile, FailedUpdate.LaunchFileLines(launch, updateFailed));
            log.Info($"After the failed update, the unelevated Setup {(launch is null ? "does not start TsuFiles" : "starts the kept TsuFiles")}" +
                     (updateFailed ? " and leaves the marker" : ""));
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log.Warn($"Could not write {launchFile}: {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// Starts TsuFiles as the signed-in user: through the unelevated Setup that started this one (the launch file), else
    /// with Explorer's token when this Setup is elevated, else directly.
    /// </summary>
    private static void StartApp(LaunchRequest launch, string? launchFile, SetupLog log)
    {
        if (launchFile is not null)
        {
            try
            {
                WriteLaunchFile(launchFile, [launch.Executable, launch.Arguments]);
                log.Info($"TsuFiles starts from the unelevated Setup: {launch.Arguments}");
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                log.Warn($"Could not write {launchFile}: {ex.Message}");
            }
        }
        if (NativeMethods.IsElevated())
        {
            if (NativeMethods.StartAsShellUser(launch.Executable, launch.Arguments, Path.GetDirectoryName(launch.Executable)!, out var error))
            {
                log.Info($"Started TsuFiles as the signed-in user: {launch.Arguments}");
                return;
            }
            // TsuFiles notices it runs elevated and offers to restart without administrator rights.
            log.Warn($"Could not start TsuFiles as the signed-in user ({error}); starting it with Setup's rights");
        }
        Start(launch, log);
    }

    private static void Start(LaunchRequest launch, SetupLog log)
    {
        try
        {
            using var _ = Process.Start(new ProcessStartInfo(launch.Executable, launch.Arguments)
            {
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(launch.Executable)!,
            });
            log.Info($"Started TsuFiles: {launch.Arguments}");
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            log.Warn($"Could not start TsuFiles: {ex.Message}");
        }
    }

    /// <summary>Deletes <paramref name="folder"/> (the uninstaller's copy and files that were in use) once this process has ended.</summary>
    private static void CleanUpAfterExit(string folder, ISetupSystem system, SetupLog log)
    {
        if (!Directory.Exists(folder))
            return;
        foreach (var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
            system.DeleteAtRestart(file);
        system.DeleteAtRestart(folder);
        try
        {
            using var _ = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"),
                $"/d /c ping -n 4 127.0.0.1 >nul & rd /s /q \"{folder}\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = Environment.SystemDirectory,
            });
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            log.Warn($"Could not clean up {folder}: {ex.Message}");
        }
    }

    private static void TryDeleteFolder(string folder)
    {
        try
        {
            Directory.Delete(folder, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    /// <summary>A message box, unless /SUPPRESSMSGBOXES (the log has everything anyway).</summary>
    private static void Tell(SetupOptions options, string text, uint icon)
    {
        if (options.CanShowMessages)
            NativeMethods.MessageBox(0, text, "TsuFiles Setup", NativeMethods.MB_OK | icon | NativeMethods.MB_SETFOREGROUND);
    }
}

/// <summary>The real installer and uninstaller behind the window.</summary>
[System.Runtime.Versioning.SupportedOSPlatform("windows")]
internal sealed class SetupRunner(SetupContext context, SetupPayload? payload, PreviousInstall? previous,
    string? folder = null, InstallRecord? record = null, string? trash = null) : ISetupRunner
{
    public InstallResult Install(InstallChoices choices, IProgress<SetupProgress> progress) =>
        new Installer(context, payload ?? throw new InvalidOperationException("No payload.")).Run(choices, previous, progress);

    /// <summary>Lets the uninstaller in the install folder end before its file is deleted.</summary>
    public Action? ReleaseFirstPhase { get; init; }

    public UninstallResult Uninstall(bool deleteSettings, IProgress<SetupProgress> progress)
    {
        try
        {
            var uninstaller = new Uninstaller(context);
            var later = uninstaller.Run(folder!, record!, deleteSettings, trash!, progress, ReleaseFirstPhase);
            return new UninstallResult(DeletedAtRestart: later.Count, CleanupFailed: uninstaller.CleanupFailed, FilesLeftIn: uninstaller.FilesLeftIn);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            context.Log.Error($"Uninstall failed: {ex}");
            return new UninstallResult(ex);
        }
    }
}
