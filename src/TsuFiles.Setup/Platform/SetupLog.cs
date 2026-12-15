// Setup's log: one line per step in %TEMP%\TsuFiles-Setup-<time>.log (or the /LOG= file). The elevated Setup and the
// one that started it write into the same file.
//
// TsuFiles (SEC-GO): a program with administrator rights never opens a file in the user's %TEMP% with those rights: a link put
// there would make it write anywhere. It writes as the signed-in user into the file the unelevated Setup named (/USERLOG), and
// into a folder only administrators can change when nobody named one.

using System.Globalization;
using System.Text;

namespace TsuFiles.Setup.Platform;

/// <summary>Where the log goes, and with whose rights (<see cref="SetupLog.PlanFor"/>).</summary>
public enum SetupLogPlace
{
    /// <summary>The /LOG= file or a new one in %TEMP%, with this program's rights.</summary>
    Own,

    /// <summary>The /LOG= file, as the signed-in user.</summary>
    AsSignedInUser,

    /// <summary>A new file in a folder only administrators can change.</summary>
    AdminFolder,
}

public sealed class SetupLog
{
    private readonly object _lock = new();
    private readonly List<string> _lines = [];

    private readonly Func<Action, bool>? _writeAs;

    /// <param name="file">The log file; null keeps the lines in memory only (tests).</param>
    /// <param name="writeAs">Runs the writing with other rights; false when it could not (the file then lacks the line).</param>
    public SetupLog(string? file, Func<Action, bool>? writeAs = null)
    {
        File = file;
        _writeAs = writeAs;
    }

    /// <summary>An administrator who starts Setup elevated with /LOG= chose that file: it is written as asked.</summary>
    public static SetupLogPlace PlanFor(SetupOptions options, bool elevated) =>
        !elevated || options.Sandbox is not null ? SetupLogPlace.Own
        : options.LogFile is null ? SetupLogPlace.AdminFolder
        : options.UserLog ? SetupLogPlace.AsSignedInUser
        : SetupLogPlace.Own;

    /// <summary>The arguments that make another Setup write into this log.</summary>
    /// <param name="asSignedInUser">This program isn't elevated and the other one is: the file is the user's.</param>
    public IReadOnlyList<string> Arguments(bool asSignedInUser) =>
        File is null ? [] : asSignedInUser || _writeAs is not null ? [$"/LOG={File}", "/USERLOG"] : [$"/LOG={File}"];

    public string? File { get; }

    /// <summary>Every line written so far (tests, and the error page's "details").</summary>
    public IReadOnlyList<string> Lines
    {
        get
        {
            lock (_lock)
                return _lines.ToList();
        }
    }

    public static string DefaultFile(string temp, string prefix) =>
        Path.Combine(temp, $"{prefix}-{DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}.log");

    public void Info(string message) => Write("INFO", message);

    public void Warn(string message) => Write("WARN", message);

    public void Error(string message) => Write("ERROR", message);

    private void Write(string level, string message)
    {
        var line = $"{DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture)} [{Environment.ProcessId}] {level} {message}";
        lock (_lock)
        {
            _lines.Add(line);
            if (File is null)
                return;
            try
            {
                void Append() => System.IO.File.AppendAllText(File, line + Environment.NewLine, Encoding.UTF8);
                if (_writeAs is null)
                    Append();
                else
                    _writeAs(Append);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or System.Security.SecurityException)
            {
                // The log must never stop Setup.
            }
        }
    }
}
