// TsuFiles (Phase CN2c-4): "tsufiles update" chỉ nói cách cập nhật bản đang dùng, không tự cập nhật và không gọi mạng.
// Bản của Scoop/winget ⇒ đúng lệnh của trình quản lý gói (TsuFiles không ghi đè thư mục của nó); bản cài bằng Setup ⇒ nút
// Cập nhật trong ứng dụng; bản di động hay chạy từ mã nguồn ⇒ trang tải. --json in cùng nội dung cho script.

using TsuFiles.Core;
using TsuFiles.Core.Updates;

namespace TsuFiles.Cli;

internal static class UpdateCommand
{
    public static int Run(CliOptions options, TextWriter output) =>
        Run(options, output, AppContext.BaseDirectory, OperatingSystem.IsWindows(), Directory.Exists, File.Exists);

    /// <param name="folder">Thư mục của tsufiles-cli.exe; test truyền thư mục giả cùng hai hàm kiểm tồn tại.</param>
    internal static int Run(CliOptions options, TextWriter output, string folder, bool windows,
        Func<string, bool> folderExists, Func<string, bool> fileExists)
    {
        var package = windows ? PackageManagerInstall.Detect(folder, folderExists) : null;
        var setup = package is null && windows
                    && (fileExists(Path.Combine(folder, "uninstall.exe")) || fileExists(Path.Combine(folder, "unins000.exe")));
        var channel = package is not null ? package.ManagerName.ToLowerInvariant() : setup ? "setup" : "download";
        var download = ForkDefaults.DownloadPageUrl; // HD-0220: trang tải về trên website, không phải trang Release GitHub
        if (options.Json)
        {
            Cli.WriteJsonDocument(output, json =>
            {
                json.WriteStartObject();
                json.WriteString("version", Help.Version);
                json.WriteString("channel", channel);
                json.WriteString("package", package?.PackageId);
                json.WriteString("command", package?.Command);
                json.WriteString("downloadUrl", download);
                json.WriteEndObject();
            });
            return Cli.Success;
        }
        output.WriteLine(package is not null
            ? CliLanguage.T($"Bản này được cài bằng {package.ManagerName}. Cập nhật bằng lệnh:\n  {package.Command}",
                $"This copy was installed with {package.ManagerName}. Update it with:\n  {package.Command}")
            : setup
                ? CliLanguage.T($"Mở TsuFiles rồi nhấn Cập nhật khi có bản mới, hoặc tải bộ cài: {download}",
                    $"Open TsuFiles and click Update when a new version is out, or download the installer: {download}")
                : CliLanguage.T($"Tải bản mới tại: {download}", $"Download the new version at: {download}"));
        return Cli.Success;
    }
}
