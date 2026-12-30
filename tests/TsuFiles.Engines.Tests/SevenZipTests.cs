// Unpacking a downloaded engine with the bundled 7-Zip (the installer's 7z archives, Tesseract). Needs engines/7zip
// (pwsh build/fetch-engines.ps1 -Only 7zip).

using System.IO.Compression;
using TsuFiles.Engines.Archives;

namespace TsuFiles.Engines.Tests;

public sealed class SevenZipTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("tsufiles-7zip-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private static SevenZip Program()
    {
        var program = SevenZip.Locate();
        Assert.SkipWhen(program is null, "7-Zip is not installed (pwsh build/fetch-engines.ps1 -Only 7zip).");
        return program!;
    }

    [Fact]
    public async Task Every_entry_is_unpacked_with_its_folder_and_name()
    {
        var program = Program();
        var archive = Path.Combine(_root, "bộ máy.zip");
        using (var zip = ZipFile.Open(archive, ZipArchiveMode.Create))
        {
            Write(zip, "readme.txt", "first");
            Write(zip, "tessdata/tiếng Việt.txt", "second");
        }
        var output = Path.Combine(_root, "out");

        await program.ExtractAsync(archive, output, TestContext.Current.CancellationToken);

        Assert.Equal("first", File.ReadAllText(Path.Combine(output, "readme.txt")));
        Assert.Equal("second", File.ReadAllText(Path.Combine(output, "tessdata", "tiếng Việt.txt")));
        Assert.Equal(2, Directory.GetFiles(output, "*", SearchOption.AllDirectories).Length);
    }

    [Fact]
    public async Task An_entry_that_leaves_the_folder_writes_nothing_outside_it()
    {
        var program = Program();
        var archive = Path.Combine(_root, "escape.zip");
        using (var zip = ZipFile.Open(archive, ZipArchiveMode.Create))
            Write(zip, "../../outside.txt", "outside");
        var output = Path.Combine(_root, "a", "b");

        // Refused or kept inside, as the 7-Zip version does it: never next to the folder.
        await Record.ExceptionAsync(() => program.ExtractAsync(archive, output, TestContext.Current.CancellationToken));

        var outside = Directory.GetFiles(_root, "outside.txt", SearchOption.AllDirectories)
            .Where(file => !file.StartsWith(output + Path.DirectorySeparatorChar, StringComparison.Ordinal));
        Assert.Empty(outside);
    }

    [Fact]
    public async Task A_file_that_is_no_archive_fails_with_its_name()
    {
        var program = Program();
        var archive = Path.Combine(_root, "broken.7z");
        File.WriteAllText(archive, "not an archive");

        var error = await Assert.ThrowsAsync<InvalidDataException>(
            () => program.ExtractAsync(archive, Path.Combine(_root, "out"), TestContext.Current.CancellationToken));

        Assert.Contains("broken.7z", error.Message);
    }

    private static void Write(ZipArchive zip, string name, string text)
    {
        using var writer = new StreamWriter(zip.CreateEntry(name).Open());
        writer.Write(text);
    }
}
