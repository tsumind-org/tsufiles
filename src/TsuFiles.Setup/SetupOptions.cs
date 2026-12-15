// Command line of Setup and the uninstaller. Setup takes the switches of the Inno Setup installer it replaces, because
// TsuFiles 1.x updates itself by running the new Setup with "/SILENT /NORESTART" (UpdateService.InstallerArguments) and
// package managers (winget) pass Inno's silent switches:
//
//   /SILENT                 no wizard: only the progress window
//   /VERYSILENT             no window at all
//   /SUPPRESSMSGBOXES       no message boxes (errors are logged; the default answer is taken)
//   /NORESTART /SP- /NOCANCEL /RESTARTEXITCODE= /CLOSEAPPLICATIONS /RESTARTAPPLICATIONS (and their /NO… forms)
//                           accepted; Setup never restarts Windows and always closes a running TsuFiles
//   /NOCLOSEAPPLICATIONS    don't force-close programs that still run from the install folder after "TsuFiles --quit"
//   /DIR="folder"           install folder (environment variables are expanded)
//   /LANG=vi                language of Setup (and of a newly installed TsuFiles): vi or en (any other code: en)
//   /TASKS="a,b"            exactly these options; /MERGETASKS="a,!b" changes the defaults. "!" unticks, "*" ticks
//                           the children too. Names: contextmenu, contextmenu\top, startup, cli, desktopicon
//   /NOICONS                no Start menu and desktop shortcuts
//   /ALLUSERS               install for all users into Program Files\TsuMIND\TsuFiles (needs administrator rights; the
//                           only way to the Windows 11 top-level menu until Setup has a trusted signing certificate)
//   /CURRENTUSER            install for this user only into %LocalAppData%\Programs\TsuMIND\TsuFiles (no administrator
//                           rights; the Windows 11 top-level menu is left out). Neither switch: the scope of the TsuFiles
//                           already installed (an all-users one stays so), else this user (TsuFiles: INSTALL_LOCATIONS.md)
//   /PORTABLE=1             only unpack TsuFiles into /DIR (no uninstaller, registry, shortcuts or PATH)
//   /LOG, /LOG="file"       Setup always logs (%TEMP%\TsuFiles-Setup-*.log; started with administrator rights:
//                           %ProgramData%\TsuFiles-Log-*\); /LOG= names the file
//   /COMPONENTS= /TYPE= /GROUP= /PASSWORD= /LOADINF= /SAVEINF=   accepted and ignored (TsuFiles has none of these)
//
// TsuFiles's own:
//   /NOLAUNCH               don't start TsuFiles at the end
//   /RELAUNCH               internal: TsuFiles's own updater started this Setup, so a silent update starts TsuFiles again
//                           (APP_INTEGRITY.md 2.7.2, HD-0214). Without it a silent update starts TsuFiles only when it closed
//                           the TsuFiles that was running (updaters of versions before the switch); winget, Scoop or a user
//                           running Setup while TsuFiles is closed leave it closed
//   /SANDBOX="folder"       test run: everything (registry, Start menu, desktop, PATH, %APPDATA%) goes into this folder,
//                           nothing on the PC is touched and no administrator rights are asked for
//   /UNINSTALL              uninstall (uninstall.exe, which has no payload, does this without the switch)
//   /LAUNCHFILE="file"      internal: the unelevated Setup that asked for administrator rights starts TsuFiles as the
//                           signed-in user from what the elevated one writes into this file
//   /USERLOG                internal: the /LOG= file is the unelevated Setup's; the elevated one writes it as the signed-in user
//   /FIRSTPHASE=<id>[,<id>] internal: the uninstaller's copy lets the uninstallers started from the install folder
//                           (processes <id>: the one that asked for administrator rights too) end before it deletes
//                           their file

namespace TsuFiles.Setup;

/// <summary>How much of Setup the user sees.</summary>
public enum SetupUi
{
    /// <summary>The wizard.</summary>
    Wizard,

    /// <summary>/SILENT: only the progress window.</summary>
    Silent,

    /// <summary>/VERYSILENT: nothing.</summary>
    VerySilent,
}

/// <summary>Where TsuFiles goes and who it is installed for.</summary>
public enum InstallScope
{
    /// <summary>All users, Program Files, HKLM (administrator rights; /ALLUSERS).</summary>
    Machine,

    /// <summary>This user, %LocalAppData%\Programs, HKCU (no administrator rights; the default of a new install).</summary>
    User,
}

/// <summary>A parsed Setup command line.</summary>
public sealed record SetupOptions
{
    public SetupUi Ui { get; init; }
    public bool SuppressMessageBoxes { get; init; }
    public string? Directory { get; init; }
    public string? Language { get; init; }
    public string? Tasks { get; init; }
    public string? MergeTasks { get; init; }
    public bool NoIcons { get; init; }
    /// <summary>/ALLUSERS or /CURRENTUSER; null: neither (<see cref="Installation.PreviousInstall.ScopeFor"/> decides).</summary>
    public InstallScope? Scope { get; init; }
    public bool Portable { get; init; }
    public string? LogFile { get; init; }

    /// <summary>/USERLOG: <see cref="LogFile"/> is in a folder of the signed-in user (TsuFiles, SEC-GO).</summary>
    public bool UserLog { get; init; }
    public bool ForceCloseApplications { get; init; } = true;
    public bool NoLaunch { get; init; }

    /// <summary>/RELAUNCH: TsuFiles's own updater started this Setup (HD-0214).</summary>
    public bool Relaunch { get; init; }
    public bool Uninstall { get; init; }
    public string? Sandbox { get; init; }
    public string? LaunchFile { get; init; }
    /// <summary>The uninstallers from the install folder that wait for the copy (TsuFiles, LO-0040: the elevated one and the one that elevated it).</summary>
    public IReadOnlyList<int> FirstPhase { get; init; } = [];

    /// <summary>Inno Setup switches that are accepted but change nothing.</summary>
    public IReadOnlyList<string> Ignored { get; init; } = [];

    /// <summary>Arguments Setup doesn't know (logged, otherwise ignored like Inno Setup does).</summary>
    public IReadOnlyList<string> Unknown { get; init; } = [];

    /// <summary>No window: errors can't be shown in the wizard.</summary>
    public bool IsSilent => Ui != SetupUi.Wizard;

    /// <summary>Message boxes may be shown (not with /SUPPRESSMSGBOXES; /VERYSILENT shows only errors).</summary>
    public bool CanShowMessages => !SuppressMessageBoxes;

    public static SetupOptions Parse(IReadOnlyList<string> args)
    {
        var options = new SetupOptions();
        var ignored = new List<string>();
        var unknown = new List<string>();
        foreach (var arg in args)
        {
            if (arg.Length < 2 || arg[0] != '/')
            {
                unknown.Add(arg);
                continue;
            }
            var equals = arg.IndexOf('=');
            var name = (equals < 0 ? arg[1..] : arg[1..equals]).ToUpperInvariant();
            var value = equals < 0 ? null : Unquote(arg[(equals + 1)..]);
            switch (name)
            {
                case "SILENT":
                    if (options.Ui == SetupUi.Wizard)
                        options = options with { Ui = SetupUi.Silent };
                    break;
                case "VERYSILENT":
                    options = options with { Ui = SetupUi.VerySilent };
                    break;
                case "SUPPRESSMSGBOXES":
                    options = options with { SuppressMessageBoxes = true };
                    break;
                case "DIR" when !string.IsNullOrWhiteSpace(value):
                    options = options with { Directory = value };
                    break;
                case "LANG" when !string.IsNullOrWhiteSpace(value):
                    options = options with { Language = value };
                    break;
                case "TASKS" when value is not null:
                    options = options with { Tasks = value };
                    break;
                case "MERGETASKS" when value is not null:
                    options = options with { MergeTasks = value };
                    break;
                case "NOICONS":
                    options = options with { NoIcons = true };
                    break;
                case "ALLUSERS":
                    options = options with { Scope = InstallScope.Machine };
                    break;
                case "CURRENTUSER":
                    options = options with { Scope = InstallScope.User };
                    break;
                case "PORTABLE":
                    options = options with { Portable = value is null || value == "1" };
                    break;
                case "LOG":
                    options = options with { LogFile = string.IsNullOrWhiteSpace(value) ? options.LogFile : value };
                    break;
                case "NOCLOSEAPPLICATIONS":
                    options = options with { ForceCloseApplications = false };
                    break;
                case "CLOSEAPPLICATIONS" or "FORCECLOSEAPPLICATIONS":
                    options = options with { ForceCloseApplications = true };
                    break;
                case "NOLAUNCH":
                    options = options with { NoLaunch = true };
                    break;
                case "RELAUNCH":
                    options = options with { Relaunch = true };
                    break;
                case "USERLOG":
                    options = options with { UserLog = true };
                    break;
                case "UNINSTALL":
                    options = options with { Uninstall = true };
                    break;
                case "SANDBOX" when !string.IsNullOrWhiteSpace(value):
                    options = options with { Sandbox = value };
                    break;
                case "FIRSTPHASE" when value is not null && ProcessIds(value) is { } ids:
                    options = options with { FirstPhase = ids };
                    break;
                case "LAUNCHFILE" when !string.IsNullOrWhiteSpace(value):
                    options = options with { LaunchFile = value };
                    break;
                case "SP-" or "NORESTART" or "NOCANCEL" or "RESTARTEXITCODE" or "NOFORCECLOSEAPPLICATIONS"
                    or "LOGCLOSEAPPLICATIONS" or "RESTARTAPPLICATIONS" or "NORESTARTAPPLICATIONS" or "COMPONENTS"
                    or "TYPE" or "GROUP" or "NOGROUP" or "PASSWORD" or "LOADINF" or "SAVEINF" or "HELP" or "?":
                    ignored.Add(arg);
                    break;
                default:
                    unknown.Add(arg);
                    break;
            }
        }
        return options with { Ignored = ignored, Unknown = unknown };
    }

    /// <summary>Process ids separated by commas; null when any of them isn't one.</summary>
    private static int[]? ProcessIds(string value)
    {
        var parts = value.Split(',');
        var ids = new int[parts.Length];
        for (var i = 0; i < parts.Length; i++)
        {
            if (!int.TryParse(parts[i], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out ids[i]))
                return null;
        }
        return ids;
    }

    /// <summary>Inno Setup takes /DIR="C:\a b" and /DIR=C:\a b alike; quotes left over from a hand-made command line go.</summary>
    private static string Unquote(string value)
    {
        var trimmed = value.Trim();
        return trimmed.Length >= 2 && trimmed[0] == '"' && trimmed[^1] == '"' ? trimmed[1..^1] : trimmed;
    }

    /// <summary>
    /// One command line from <paramref name="args"/> with the quoting Windows programs (CommandLineToArgvW and the C
    /// runtime) undo: for starting Setup again with administrator rights.
    /// </summary>
    public static string Join(IEnumerable<string> args) => string.Join(' ', args.Select(Quote));

    /// <summary>Quotes one argument for <see cref="Join"/>.</summary>
    public static string Quote(string arg)
    {
        if (arg.Length > 0 && arg.IndexOfAny([' ', '\t', '\n', '\v', '"']) < 0)
            return arg;
        var builder = new System.Text.StringBuilder("\"");
        var backslashes = 0;
        foreach (var c in arg)
        {
            if (c == '\\')
            {
                backslashes++;
                continue;
            }
            // Backslashes before a quote are doubled, and the quote is escaped.
            builder.Append('\\', c == '"' ? backslashes * 2 + 1 : backslashes);
            backslashes = 0;
            builder.Append(c);
        }
        // Backslashes before the closing quote are doubled.
        return builder.Append('\\', backslashes * 2).Append('"').ToString();
    }
}
