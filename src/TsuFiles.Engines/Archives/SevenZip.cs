// Runs TsuFiles's own copy of the 7-Zip console program (engines/7zip: 7z.exe + 7z.dll, GNU LGPL with the unRAR
// restriction, used as a separate process) to unpack downloaded engines, and turns its messages into clear errors.
// 7-Zip installed on the system is never used.

using TsuFiles.Engines.Infrastructure;

namespace TsuFiles.Engines.Archives;

/// <summary>The bundled 7-Zip console program.</summary>
internal sealed class SevenZip(string executable)
{
    /// <summary>Archives can be many gigabytes; the timeout only ends a process that hangs.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromHours(6);

    /// <summary>
    /// Password passed when reading, so 7-Zip never waits for one on the console. Unencrypted archives ignore it; for
    /// encrypted ones 7-Zip reports "Wrong password", which becomes the "password-protected" message.
    /// </summary>
    private const string NoPassword = "-ptsufiles-no-password";

    public string Executable { get; } = executable;

    /// <summary>TsuFiles's own copy (engines/7zip), never one installed on the system.</summary>
    public static SevenZip? Locate() =>
        EngineEnvironment.FindBundled("7zip") is { } folder
        && EngineEnvironment.FirstExisting(Path.Combine(folder, OperatingSystem.IsWindows() ? "7z.exe" : "7zz")) is { } exe
            ? new SevenZip(exe)
            : null;

    /// <summary>
    /// Unpacks every entry of <paramref name="archive"/> into <paramref name="outputDirectory"/>. Clashing names ("A.txt"
    /// and "a.txt" on Windows) are renamed, not overwritten. On Windows the archive's Mark of the Web goes onto every
    /// unpacked file (-snz), as Explorer does.
    /// </summary>
    public async Task ExtractAsync(string archive, string outputDirectory, CancellationToken cancellationToken)
    {
        List<string> args = ["x", "-y", "-aou", "-sccUTF-8", "-scsUTF-8", "-bsp0", "-bb0", NoPassword, "-o" + Path.GetFullPath(outputDirectory)];
        if (OperatingSystem.IsWindows())
            args.Add("-snz");
        args.AddRange(["--", Path.GetFullPath(archive)]);

        var result = await RunAsync(args, cancellationToken);
        if (result.ExitCode is 0 or 1 || result.ExitCode == 2 && OnlyLinkErrors(result))
            return;
        throw Failure(archive, result);
    }

    private Task<ProcessResult> RunAsync(IEnumerable<string> arguments, CancellationToken cancellationToken) =>
        ProcessRunner.RunAsync(Executable, arguments, Timeout, cancellationToken);

    /// <summary>True when every error 7-Zip reported is about a link it did not create (we never want links).</summary>
    private static bool OnlyLinkErrors(ProcessResult result)
    {
        var errors = ErrorLines(result).ToList();
        return errors.Count > 0 && errors.All(e =>
            e.Contains("symbolic link", StringComparison.OrdinalIgnoreCase)
            || e.Contains("Dangerous link", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Turns a failed 7-Zip run on an archive into an exception with a message users understand.</summary>
    private static Exception Failure(string archive, ProcessResult result)
    {
        var name = Path.GetFileName(archive);
        var text = result.StandardError + "\n" + result.StandardOutput;
        bool Has(string s) => text.Contains(s, StringComparison.OrdinalIgnoreCase);

        if (Has("Wrong password") || Has("encrypted archive"))
            return new InvalidDataException($"{name} is password-protected. TsuFiles cannot unpack encrypted archives.");
        if (Has("Cannot open the file as") || Has("Is not archive") || Has("Can not open the file as"))
            return new InvalidDataException($"{name} is not a valid archive, or not the kind its extension says.");
        if (Has("Unexpected end") || Has("Data Error") || Has("CRC Failed") || Has("Headers Error") || Has("Missing volume"))
            return new InvalidDataException($"{name} is damaged or incomplete ({ErrorText(result)}).");
        return new InvalidOperationException($"7-Zip could not read {name} (exit {result.ExitCode}). {ErrorText(result)}".Trim());
    }

    /// <summary>
    /// The lines of 7-Zip's output that describe errors ("ERROR: ...", and the lines under an "ERRORS:" heading),
    /// without its banner and statistics.
    /// </summary>
    private static IEnumerable<string> ErrorLines(ProcessResult result)
    {
        var underHeading = false;
        foreach (var line in (result.StandardError + "\n" + result.StandardOutput).Split('\n').Select(l => l.Trim()))
        {
            if (line is "ERRORS:" or "WARNINGS:")
            {
                underHeading = true;
                continue;
            }
            if (line.Length == 0)
            {
                underHeading = false;
                continue;
            }
            if (underHeading
                || line.StartsWith("ERROR", StringComparison.OrdinalIgnoreCase)
                || line.StartsWith("Open ERROR", StringComparison.OrdinalIgnoreCase)
                || line.StartsWith("WARNING", StringComparison.OrdinalIgnoreCase))
                yield return line;
        }
    }

    private static string ErrorText(ProcessResult result)
    {
        var lines = ErrorLines(result).Distinct().Take(3).ToList();
        return string.Join(" ", lines.Count > 0 ? lines : result.StandardError.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).Take(3));
    }
}
