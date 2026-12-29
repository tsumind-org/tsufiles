// A copy of an optional engine the user already has (Settings → Engines → "Use my copy…") is found from the program
// they picked, wins over TsuFiles's download, and is refused when its folder lacks a program the engine needs.

using TsuFiles.Engines.Ebooks;
using TsuFiles.Engines.Infrastructure;
using TsuFiles.Engines.Office;

namespace TsuFiles.Engines.Tests;

[Collection("EngineEnvironment")] // OwnCopies is process-wide
public sealed class OwnCopyTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("tsufiles-own-").FullName;

    public void Dispose()
    {
        EngineEnvironment.OwnCopies = new Dictionary<string, string>();
        try { Directory.Delete(_folder, true); } catch (IOException) { }
    }

    private string Program(string relative)
    {
        var path = Path.Combine(_folder, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, [0x4D, 0x5A]);
        return path;
    }

    [Fact]
    public void The_users_own_copy_wins_over_tsufiles_download()
    {
        var tesseract = Program(Path.Combine("tesseract", "bin", EngineEnvironment.ProgramName("tesseract.exe")));

        EngineEnvironment.OwnCopies = new Dictionary<string, string>
        {
            ["tesseract"] = Path.Combine(_folder, "tesseract"), // the folder of a build: its bin\ is found
        };

        Assert.Equal(tesseract, EngineEnvironment.OwnProgram("tesseract", "tesseract.exe"));
    }

    [Fact]
    public void A_folder_without_the_program_is_not_used()
    {
        var other = Program(Path.Combine("tools", EngineEnvironment.ProgramName("other.exe")));

        Assert.Null(EngineEnvironment.FolderWithPrograms("tesseract", other));
        EngineEnvironment.OwnCopies = new Dictionary<string, string> { ["tesseract"] = other };
        Assert.Null(EngineEnvironment.OwnCopyFolder("tesseract"));
        Assert.Null(EngineEnvironment.OwnProgram("tesseract", "tesseract.exe"));
    }
}

/// <summary>Runs alone: while OwnCopies points at fake programs, no other engine test may convert.</summary>
[CollectionDefinition("EngineEnvironment", DisableParallelization = true)]
public sealed class EngineEnvironmentCollection;

[Collection("EngineEnvironment")] // changes PATH and the system-copy cache
public sealed class SystemCopyTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("tsufiles-path-").FullName;
    private readonly string? _path = Environment.GetEnvironmentVariable("PATH");

    public void Dispose()
    {
        Environment.SetEnvironmentVariable("PATH", _path);
        EngineEnvironment.ForgetSystemCopies();
        try { Directory.Delete(_folder, true); } catch (IOException) { }
    }

    [Fact]
    public void A_tool_on_the_path_is_found_when_tsufiles_has_no_copy()
    {
        File.WriteAllBytes(Path.Combine(_folder, EngineEnvironment.ProgramName("tesseract.exe")), [0x4D, 0x5A]);
        Environment.SetEnvironmentVariable("PATH", _folder + Path.PathSeparator + _path);
        EngineEnvironment.ForgetSystemCopies();

        Assert.Equal(_folder, EngineEnvironment.SystemCopyFolder("tesseract"));
        Assert.Equal(Path.Combine(_folder, EngineEnvironment.ProgramName("tesseract.exe")), EngineEnvironment.SystemProgram("tesseract", "tesseract.exe"));
    }

    [Fact]
    [System.Runtime.Versioning.SupportedOSPlatform("windows")] // skips elsewhere
    public void LibreOffice_is_found_in_the_folder_its_installer_recorded()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "The Windows registry.");
        const string key = @"Software\TsuFilesTests\LibreOffice\UNO\InstallPath";
        File.WriteAllBytes(Path.Combine(_folder, "soffice.exe"), [0x4D, 0x5A]);
        try
        {
            using (var written = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(key))
                written.SetValue(null, $"\"{_folder}\"");

            var folders = EngineEnvironment.RegisteredFolders(key);

            Assert.Contains(_folder, folders);
            Assert.Equal(_folder, EngineEnvironment.FolderWithPrograms("libreoffice", _folder));
            Assert.Empty(EngineEnvironment.RegisteredFolders(@"Software\TsuFilesTests\Missing"));
        }
        finally
        {
            Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(@"Software\TsuFilesTests", throwOnMissingSubKey: false);
        }
    }

    [Theory]
    [InlineData("tesseract", "10.04.0\r\n", "10.4")]
    [InlineData("libreoffice", "[Version]\nAllLanguages=en-US\nMsiProductVersion=25.2.4.3\n", "25.2")]
    [InlineData("libreoffice", "LibreOffice 26.2.6.2 98d5f8\n", "26.2")]
    // LibreOffice 26.8's version.ini has no MsiProductVersion; Installed adds soffice.exe's product version to it.
    [InlineData("libreoffice", "[Version]\nUpdateID=LibreOffice_26_en-US_de\nVendor=The Document Foundation\n", null)]
    [InlineData("libreoffice", "[Version]\nUpdateID=LibreOffice_26_en-US_de\nVendor=The Document Foundation\nLibreOffice 26.8.1.1", "26.8")]
    public void Versions_are_read_from_each_program(string id, string output, string? expected) =>
        Assert.Equal(expected is null ? null : Version.Parse(expected), CopyVersions.ParseVersion(id, output));

    [Fact]
    public void A_libreoffice_without_msi_version_is_told_by_its_program()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "version.ini is read on Windows only");
        // Any program with a version resource stands in for soffice.exe.
        var program = Environment.ProcessPath!;
        var folder = Directory.CreateTempSubdirectory("tsufiles-lo-version-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(folder, "version.ini"), "[Version]\nVendor=The Document Foundation\n");
            File.Copy(program, Path.Combine(folder, "soffice.exe"));
            var product = System.Diagnostics.FileVersionInfo.GetVersionInfo(program);

            Assert.Equal(new Version(product.ProductMajorPart, product.ProductMinorPart), CopyVersions.Installed("libreoffice", folder));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void Expected_versions_come_from_engines_json() =>
        Assert.NotNull(CopyVersions.Expected("tesseract"));
}
