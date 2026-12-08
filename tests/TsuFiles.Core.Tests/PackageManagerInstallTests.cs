// Phase CN2c-4: nhận biết bản cài qua Scoop/winget theo thư mục chương trình (chỉ thao tác chuỗi, nên chạy được trên Linux).

using TsuFiles.Core.Updates;

namespace TsuFiles.Core.Tests;

public sealed class PackageManagerInstallTests
{
    private static Func<string, bool> Folders(params string[] existing) =>
        path => existing.Contains(path, StringComparer.OrdinalIgnoreCase);

    [Theory]
    [InlineData(@"C:\Users\an\scoop\apps\tsufiles\2.4.1-vn.1\")]
    [InlineData(@"C:\Users\an\scoop\apps\tsufiles\current")]
    public void Scoop_copy_of_the_user_is_found(string folder)
    {
        var install = PackageManagerInstall.Detect(folder, Folders(@"C:\Users\an\scoop\shims"));

        Assert.NotNull(install);
        Assert.Equal(PackageManager.Scoop, install.Manager);
        Assert.Equal("tsufiles", install.PackageId);
        Assert.False(install.Global);
        Assert.Equal(@"C:\Users\an\scoop\apps\tsufiles\current", install.AppFolder);
        Assert.Equal("scoop update tsufiles", install.Command);
    }

    [Fact]
    public void Old_scoop_name_is_kept()
    {
        var install = PackageManagerInstall.Detect(@"D:\scoop\apps\tsudev-files\current\", Folders(@"D:\scoop\shims"));

        Assert.Equal("tsudev-files", install?.PackageId);
        Assert.Equal("scoop update tsudev-files", install?.Command);
    }

    [Fact]
    public void Global_scoop_copy_needs_the_global_switch()
    {
        var install = PackageManagerInstall.Detect(@"C:\ProgramData\scoop\apps\tsufiles\current", Folders(@"C:\ProgramData\scoop\shims"));

        Assert.True(install?.Global);
        Assert.Equal("scoop update tsufiles --global", install?.Command);
    }

    [Fact]
    public void Apps_folder_without_scoop_shims_is_not_scoop()
    {
        Assert.Null(PackageManagerInstall.Detect(@"C:\Tools\apps\tsufiles\current", Folders()));
    }

    [Theory]
    [InlineData(@"C:\Users\an\AppData\Local\Microsoft\WinGet\Packages\tsumind.TsuFiles_Microsoft.Winget.Source_8wekyb3d8bbwe", "tsumind.TsuFiles")]
    [InlineData(@"C:\Program Files\WinGet\Packages\tsudev.Files_Microsoft.Winget.Source_8wekyb3d8bbwe\TsuFiles\", "tsudev.Files")]
    public void Winget_portable_copy_is_found(string folder, string id)
    {
        var install = PackageManagerInstall.Detect(folder, Folders());

        Assert.NotNull(install);
        Assert.Equal(PackageManager.Winget, install.Manager);
        Assert.Equal(id, install.PackageId);
        Assert.Equal(folder.TrimEnd('\\'), install.AppFolder);
        Assert.Equal($"winget upgrade --id {id} --exact", install.Command);
    }

    [Theory]
    [InlineData(@"C:\Users\an\AppData\Local\Programs\TsuMIND\TsuFiles\")] // Setup (kể cả winget chạy Setup.exe)
    [InlineData(@"D:\TsuFiles-portable")]
    [InlineData(@"C:\Users\an\AppData\Local\Microsoft\WinGet\Packages\khong-co-gach-duoi")]
    [InlineData(@"C:\Users\an\AppData\Local\Microsoft\WinGet\Packages\a b;c.d_x")] // mã có ký tự lạ
    [InlineData(@"C:\Users\an\scoop\apps\tsu files\current")] // tên Scoop có khoảng trắng
    [InlineData(@"C:\Users\an\scoop\apps\..\current")]
    [InlineData("")]
    public void Other_copies_are_not_package_manager_copies(string folder)
    {
        Assert.Null(PackageManagerInstall.Detect(folder, Folders(@"C:\Users\an\scoop\shims")));
    }

    [Fact]
    public void Winget_check_never_asks_anything()
    {
        Assert.Contains("--disable-interactivity", PackageManagerInstall.WingetCheckArguments("tsumind.TsuFiles"));
        Assert.Contains("--upgrade-available", PackageManagerInstall.WingetCheckArguments("tsumind.TsuFiles"));
        Assert.Equal(-1978335212, PackageManagerInstall.WingetNoPackageFound);
    }
}
