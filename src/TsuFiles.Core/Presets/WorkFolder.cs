// Temporary folders beside an output, which a watched folder must not take for new files.

namespace TsuFiles.Core.Presets;

/// <summary>Names of the temporary folders TsuFiles works in beside an output.</summary>
public static class WorkFolder
{
    private const string Prefix = ".tsufiles-copy-";

    /// <summary>Tiền tố thư mục tạm của bản 2.4.x: còn sót sau một lần chép dở thì vẫn là thư mục tạm, không phải nội dung.</summary>
    private const string LegacyPrefix = ".filee-copy-";

    /// <summary>A name <see cref="Contains"/> knows: for a folder an engine works in beside the output.</summary>
    public static string NameFor(string what) => $"{Prefix}{what}-{Guid.NewGuid():N}.tmp";

    /// <summary>True for a temporary folder, also one an earlier version left behind, and for the files in it.</summary>
    public static bool Contains(string path) => path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
        .Any(part => (part.StartsWith(Prefix, StringComparison.Ordinal) || part.StartsWith(LegacyPrefix, StringComparison.Ordinal))
                     && part.EndsWith(".tmp", StringComparison.Ordinal));
}
