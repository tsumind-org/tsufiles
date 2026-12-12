// Builds archive test inputs in code: folder trees with Korean names, ZIPs (System.IO.Compression), lzip files, and raw
// bzip2 / LZMA streams taken from what the bundled 7-Zip writes.

using System.IO.Compression;
using System.Text;
using TsuFiles.Engines.Archives;
using TsuFiles.Engines.Infrastructure;

namespace TsuFiles.Engines.Tests;

internal static class ArchiveBuilders
{
    /// <summary>A fixed modification time for checking that times survive.</summary>
    public static readonly DateTime KnownTime = new(2021, 5, 6, 7, 8, 10, DateTimeKind.Local);

    /// <summary>
    /// Creates <paramref name="name"/> below <paramref name="parent"/> with a Korean file name, a nested folder with
    /// a Korean name, an empty folder, and a file with <see cref="KnownTime"/>.
    /// </summary>
    public static string MakeTree(string parent, string name)
    {
        var root = Path.Combine(parent, name);
        Directory.CreateDirectory(Path.Combine(root, "docs", "보고서"));
        Directory.CreateDirectory(Path.Combine(root, "empty"));
        File.WriteAllText(Path.Combine(root, "readme.txt"), "TsuFiles archive test\n");
        File.WriteAllText(Path.Combine(root, "한글 문서.txt"), "안녕하세요, archive 文件");
        File.WriteAllText(Path.Combine(root, "docs", "보고서", "data.csv"), "a,b\n1,2\n");
        File.WriteAllBytes(Path.Combine(root, "docs", "noise.bin"), Noise(200_000, 7));
        File.SetLastWriteTime(Path.Combine(root, "readme.txt"), KnownTime);
        return root;
    }

    /// <summary>Relative path → SHA-256 of every file below <paramref name="root"/>, and "dir/" for empty folders.</summary>
    public static SortedDictionary<string, string> Snapshot(string root)
    {
        var result = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
            result[Relative(root, file)] = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(file)));
        foreach (var dir in Directory.EnumerateDirectories(root, "*", SearchOption.AllDirectories))
            if (!Directory.EnumerateFileSystemEntries(dir).Any())
                result[Relative(root, dir) + "/"] = "";
        return result;
    }

    private static string Relative(string root, string path) => Path.GetRelativePath(root, path).Replace('\\', '/');

    /// <summary>Pseudo-random bytes (compress badly, like photos).</summary>
    public static byte[] Noise(int length, int seed)
    {
        var bytes = new byte[length];
        new Random(seed).NextBytes(bytes);
        return bytes;
    }

    /// <summary>Text that compresses well but not trivially (for multi-block bzip2).</summary>
    public static byte[] Words(int length)
    {
        var sb = new StringBuilder();
        var random = new Random(42);
        string[] words = ["파일", "변환", "archive", "TsuFiles", "압축", "folder", "데이터", "zip", "문서", "7-Zip", "\n"];
        while (sb.Length < length)
            sb.Append(words[random.Next(words.Length)]).Append(' ');
        return Encoding.UTF8.GetBytes(sb.ToString())[..length];
    }

    /// <summary>The bundled 7-Zip, or null when engines/7zip is missing.</summary>
    public static string? SevenZipExe => SevenZip.Locate()?.Executable;

    /// <summary>Runs 7-Zip with the given arguments and fails the test on an error.</summary>
    public static async Task Run7zAsync(params string[] args)
    {
        var result = await ProcessRunner.RunAsync(SevenZipExe!, args, TimeSpan.FromMinutes(2), CancellationToken.None);
        Assert.True(result.ExitCode == 0, $"7z {string.Join(' ', args)}: {result.StandardOutput} {result.StandardError}");
    }

    /// <summary>Standard bzip2 stream of <paramref name="data"/> written by 7-Zip at level 9 ("BZh9", 900k blocks).</summary>
    public static async Task<byte[]> Bzip2Async(byte[] data, string workDir)
    {
        var dir = Directory.CreateDirectory(Path.Combine(workDir, "bz-" + Guid.NewGuid().ToString("N")[..6])).FullName;
        var input = Path.Combine(dir, "data.bin");
        await File.WriteAllBytesAsync(input, data);
        var output = Path.Combine(dir, "data.bz2");
        await Run7zAsync("a", "-tbzip2", "-mx9", "-mmt=off", output, input);
        return await File.ReadAllBytesAsync(output);
    }

    /// <summary>
    /// A raw LZMA stream (lc=3, lp=0, pb=2, 1 MiB dictionary) of <paramref name="data"/>: 7-Zip writes it into a .7z
    /// without header compression, where the only packed stream starts at offset 32 and is as long as the "next
    /// header offset" of the signature header says.
    /// </summary>
    public static async Task<byte[]> RawLzmaAsync(byte[] data, bool endMarker, string workDir)
    {
        var dir = Directory.CreateDirectory(Path.Combine(workDir, "lzma-" + Guid.NewGuid().ToString("N")[..6])).FullName;
        var input = Path.Combine(dir, "data.bin");
        await File.WriteAllBytesAsync(input, data);
        var output = Path.Combine(dir, "data.7z");
        await Run7zAsync("a", "-t7z", "-m0=LZMA:d=1m:lc=3:lp=0:pb=2" + (endMarker ? ":eos" : ""), "-mhc=off", "-mf=off",
            "-ms=off", "-mmt=off", output, input);
        var archive = await File.ReadAllBytesAsync(output);
        var packedSize = (int)BitConverter.ToInt64(archive, 12);
        return archive[32..(32 + packedSize)];
    }

    /// <summary>An lzip member of <paramref name="data"/> (see LzipReader).</summary>
    public static async Task<byte[]> LzipAsync(byte[] data, string workDir)
    {
        var lzma = await RawLzmaAsync(data, endMarker: true, workDir);
        using var ms = new MemoryStream();
        ms.Write("LZIP"u8);
        ms.WriteByte(1);
        ms.WriteByte(20); // 2^20 = 1 MiB dictionary
        ms.Write(lzma);
        ms.Write(BitConverter.GetBytes(Crc32.Compute(data)));
        ms.Write(BitConverter.GetBytes((long)data.Length));
        ms.Write(BitConverter.GetBytes(6L + lzma.Length + 20));
        return ms.ToArray();
    }
}
