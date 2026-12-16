// What an install or uninstall works with, and what it reports back.

using TsuFiles.Setup.Platform;

namespace TsuFiles.Setup.Installation;

/// <param name="Sandbox">A /SANDBOX run: TsuFiles is never started.</param>
public sealed record SetupContext(ISetupRegistry Registry, ISetupSystem System, SetupPaths Paths, SetupLog Log, bool Sandbox = false);

/// <summary>What the user chose (or the command line said).</summary>
/// <param name="Folder">The install folder.</param>
/// <param name="Engines">Engine packages TsuFiles downloads when it starts (a fresh install's choice).</param>
/// <param name="Language">Setup's language.</param>
/// <param name="LanguagePicked">The user picked <paramref name="Language"/> (or /LANG= did): a fresh TsuFiles starts in
/// it too. Otherwise TsuFiles keeps following Windows' language.</param>
/// <param name="NoIcons">/NOICONS: no Start menu or desktop shortcut.</param>
/// <param name="Portable">/PORTABLE=1: only the files.</param>
/// <param name="ForceClose">Programs still running from the install folder after "TsuFiles --quit" are ended.</param>
public sealed record InstallChoices(
    string Folder,
    InstallScope Scope,
    SetupTasks Tasks,
    IReadOnlyList<string> Engines,
    string Language,
    bool LanguagePicked = false,
    bool NoIcons = false,
    bool Portable = false,
    bool ForceClose = true);

/// <summary>What Setup is doing (the progress page shows it in the UI language).</summary>
public enum SetupStep
{
    Verifying,
    Closing,
    RemovingOld,
    Copying,
    ExplorerMenu,
    Finishing,
    RollingBack,
    Removing,
}

public sealed record SetupProgress(SetupStep Step, double Fraction);

/// <summary>Something that didn't work but leaves a working TsuFiles.</summary>
public abstract record SetupWarning;

/// <summary>Windows didn't register the top-level Explorer menu (TsuFiles is still under "Show more options").</summary>
public sealed record ExplorerMenuWarning(string Error) : SetupWarning;

/// <summary>Programs that need a Microsoft Visual C++ runtime this PC doesn't have.</summary>
public sealed record RuntimeWarning(IReadOnlyList<MissingRuntime> Missing) : SetupWarning;

/// <summary>Start TsuFiles as the signed-in user with these arguments.</summary>
public sealed record LaunchRequest(string Executable, string Arguments);

/// <summary>A problem with a message for the user (the key of a translated text and its arguments).</summary>
public sealed class SetupException(string textKey, string message, params string[] arguments) : Exception(message)
{
    public string TextKey { get; } = textKey;
    public IReadOnlyList<string> Arguments { get; } = arguments;
}

/// <summary>How an uninstall went: <paramref name="Error"/> is null when it worked.</summary>
/// <param name="DeletedAtRestart">Files and folders still in use, which Windows deletes at the next restart.</param>
/// <param name="CleanupFailed">TsuFiles is gone, but what it registered for the user (see <see cref="Uninstaller.CleanupFailed"/>) may be left.</param>
/// <param name="FilesLeftIn">The folder, or the two folders, where files that do nothing now stay until the user deletes them (see <see cref="Uninstaller.FilesLeftIn"/>).</param>
public sealed record UninstallResult(Exception? Error = null, int DeletedAtRestart = 0, bool CleanupFailed = false, string? FilesLeftIn = null);

/// <summary>How an installation went.</summary>
/// <param name="Error">Why it failed; null when it worked.</param>
/// <param name="RolledBack">The install folder is as it was before (the previous TsuFiles still works).</param>
/// <param name="Reopen">TsuFiles (CN2c-3): a failed update closed the TsuFiles that was running; this starts the version
/// kept (null when its program is gone).</param>
/// <param name="ClosedApp">TsuFiles (CN2c-3): the update closed the TsuFiles that was running (and, when it failed, did so after
/// closing it).</param>
/// <param name="Update">TsuFiles (HD-0214): an update of an installed TsuFiles, not a fresh install.</param>
public sealed record InstallResult(LaunchRequest? Launch, IReadOnlyList<SetupWarning> Warnings, Exception? Error = null, bool RolledBack = false,
    LaunchRequest? Reopen = null, bool ClosedApp = false, bool Update = false)
{
    public bool Succeeded => Error is null;
}
