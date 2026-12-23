// Phase CN2c-4: "tsufiles update" in đúng lệnh của trình quản lý gói, không gọi mạng, không khởi tạo engine.

using System.Text.Json;

namespace TsuFiles.Cli.Tests;

public sealed class UpdateCommandTests
{
    private static JsonElement Json(string folder, bool windows, string[] folders, string[] files)
    {
        var output = new StringWriter();
        var options = CliOptions.Parse(["update", "--json"]);
        Assert.Null(options.Error);

        var code = UpdateCommand.Run(options, output, folder, windows,
            path => folders.Contains(path, StringComparer.OrdinalIgnoreCase),
            path => files.Contains(path, StringComparer.OrdinalIgnoreCase));

        Assert.Equal(Cli.Success, code);
        return JsonDocument.Parse(output.ToString()).RootElement.Clone();
    }

    [Fact]
    public void Scoop_copy_gets_the_scoop_command()
    {
        var json = Json(@"C:\Users\an\scoop\apps\tsufiles\current\", true, [@"C:\Users\an\scoop\shims"], []);

        Assert.Equal("scoop", json.GetProperty("channel").GetString());
        Assert.Equal("tsufiles", json.GetProperty("package").GetString());
        Assert.Equal("scoop update tsufiles", json.GetProperty("command").GetString());
    }

    [Fact]
    public void Winget_copy_gets_the_winget_command()
    {
        var json = Json(@"C:\Users\an\AppData\Local\Microsoft\WinGet\Packages\tsumind.TsuFiles_Microsoft.Winget.Source_8wekyb3d8bbwe\", true, [], []);

        Assert.Equal("winget", json.GetProperty("channel").GetString());
        Assert.Equal("winget upgrade --id tsumind.TsuFiles --exact", json.GetProperty("command").GetString());
    }

    [Fact]
    public void Setup_copy_points_to_the_app()
    {
        const string folder = @"C:\Users\an\AppData\Local\Programs\TsuMIND\TsuFiles";
        var json = Json(folder, true, [], [Path.Combine(folder, "uninstall.exe")]);

        Assert.Equal("setup", json.GetProperty("channel").GetString());
        Assert.Equal(JsonValueKind.Null, json.GetProperty("command").ValueKind);
        Assert.Equal("https://files.tsumind.com/download/", json.GetProperty("downloadUrl").GetString()); // HD-0220
    }

    [Fact]
    public void Other_systems_get_the_download_page()
    {
        var json = Json("/home/an/scoop/apps/tsufiles/current", false, ["/home/an/scoop/shims"], []);

        Assert.Equal("download", json.GetProperty("channel").GetString());
    }

    [Fact]
    public async Task Update_runs_without_loading_engines()
    {
        var output = new StringWriter();
        var errors = new StringWriter();

        var code = await Cli.RunAsync(["update"], output, errors, TestContext.Current.CancellationToken,
            () => throw new InvalidOperationException("update must not initialize engines."));

        Assert.Equal(Cli.Success, code);
        Assert.Equal("", errors.ToString());
        Assert.Contains("https://files.tsumind.com/download/", output.ToString());
    }
}
