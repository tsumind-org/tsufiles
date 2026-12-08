// TsuFiles (Phase CN2c-4, APP_INTEGRITY.md mục 2.7): bản cài qua trình quản lý gói (Scoop, winget dạng portable) do trình
// quản lý gói giữ sổ phiên bản, nên TsuFiles không tự ghi đè thư mục của nó: nút Cập nhật gọi trình quản lý gói, còn
// `tsufiles update` in đúng lệnh. Nhận biết chỉ theo thư mục chứa chương trình (không đọc registry, không gọi mạng):
//   Scoop:  <gốc>\apps\<tên gói>\<phiên bản hoặc current>\TsuFiles.exe, <gốc> có thư mục shims (gốc riêng của người dùng
//           ~\scoop hay gốc chung %ProgramData%\scoop đều vậy).
//   winget: <...>\WinGet\Packages\<mã gói>_<nguồn>\TsuFiles.exe (gói portable/zip; %LOCALAPPDATA%\Microsoft\WinGet\Packages
//           hoặc %ProgramFiles%\WinGet\Packages). Gói winget dạng trình cài (Setup.exe) nằm ở thư mục cài thường: Setup tự
//           cập nhật và winget đọc lại phiên bản từ mục gỡ cài đặt, nên không cần nhận biết.

using System.Text.RegularExpressions;

namespace TsuFiles.Core.Updates;

public enum PackageManager
{
    Scoop,
    Winget,
}

/// <param name="Manager">Trình quản lý gói đã cài bản này.</param>
/// <param name="PackageId">Tên gói Scoop (vd. <c>tsufiles</c>) hoặc mã gói winget (vd. <c>tsumind.TsuFiles</c>).</param>
/// <param name="Global">Scoop: gói nằm ở gốc chung (cần <c>--global</c> và quyền quản trị).</param>
/// <param name="AppFolder">Thư mục chương trình sau khi cập nhật (Scoop: <c>...\current</c>; winget: thư mục gói).</param>
public sealed partial record PackageManagerInstall(PackageManager Manager, string PackageId, bool Global, string AppFolder)
{
    /// <summary>Tên hiển thị của trình quản lý gói ("Scoop", "winget").</summary>
    public string ManagerName => Manager == PackageManager.Scoop ? "Scoop" : "winget";

    /// <summary>Lệnh người dùng tự gõ để cập nhật (in ở <c>tsufiles update</c>).</summary>
    public string Command => Manager == PackageManager.Scoop
        ? $"scoop update {PackageId}{(Global ? " --global" : "")}"
        : $"winget upgrade --id {PackageId} --exact";

    /// <summary>Hỏi winget gói này có bản mới chưa (mã thoát 0 = có; <see cref="WingetNoPackageFound"/> = kho chưa có).</summary>
    public static IReadOnlyList<string> WingetCheckArguments(string id) =>
        ["list", "--id", id, "--exact", "--upgrade-available", "--accept-source-agreements", "--disable-interactivity"];

    /// <summary>APPINSTALLER_CLI_ERROR_NO_APPLICATIONS_FOUND (0x8A150014): không có gói nào khớp, ở đây là chưa có bản mới.</summary>
    public const int WingetNoPackageFound = unchecked((int)0x8A150014);

    /// <summary>
    /// Nhận biết từ thư mục chứa chương trình đang chạy (<see cref="AppContext.BaseDirectory"/>; với <c>tsufiles-cli.exe</c>
    /// cũng là thư mục đó). Null khi không phải bản của trình quản lý gói (Setup, bản di động, chạy từ mã nguồn).
    /// </summary>
    /// <param name="folderExists">Kiểm thư mục tồn tại (test thay bằng tập thư mục giả).</param>
    public static PackageManagerInstall? Detect(string baseDirectory, Func<string, bool>? folderExists = null)
    {
        folderExists ??= Directory.Exists;
        // Chỉ thao tác chuỗi (không Path.GetFullPath): test chạy cả trên Linux với đường dẫn Windows.
        var trimmed = baseDirectory.TrimEnd('\\', '/');
        var parts = trimmed.Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0 || parts.Any(p => p is "." or ".."))
            return null;
        var separator = trimmed.Contains('\\') ? '\\' : '/';
        return DetectScoop(trimmed, parts, separator, folderExists) ?? DetectWinget(trimmed, parts);
    }

    private static PackageManagerInstall? DetectScoop(string folder, string[] parts, char separator, Func<string, bool> folderExists)
    {
        // <gốc>\apps\<tên>\<phiên bản hoặc current>
        if (parts.Length < 4 || !parts[^3].Equals("apps", StringComparison.OrdinalIgnoreCase))
            return null;
        var name = parts[^2];
        if (!ScoopName().IsMatch(name))
            return null;
        var appDir = Parent(folder);
        var root = Parent(Parent(appDir));
        if (!folderExists(root + separator + "shims"))
            return null;
        var global = parts.Any(p => p.Equals("ProgramData", StringComparison.OrdinalIgnoreCase))
                     || SameFolder(root, Environment.GetEnvironmentVariable("SCOOP_GLOBAL"));
        return new PackageManagerInstall(PackageManager.Scoop, name, global, appDir + separator + "current");
    }

    private static PackageManagerInstall? DetectWinget(string folder, string[] parts)
    {
        // ...\WinGet\Packages\<mã>_<nguồn>[\thư mục con trong zip]: winget cài lại vào đúng thư mục đó khi nâng cấp.
        for (var i = parts.Length - 1; i >= 2; i--)
        {
            if (!parts[i - 1].Equals("Packages", StringComparison.OrdinalIgnoreCase)
                || !parts[i - 2].Equals("WinGet", StringComparison.OrdinalIgnoreCase))
                continue;
            // Mã gói của TsuMIND không chứa "_"; nguồn mặc định là "Microsoft.Winget.Source_8wekyb3d8bbwe".
            var cut = parts[i].IndexOf('_');
            var id = cut > 0 ? parts[i][..cut] : "";
            return WingetId().IsMatch(id) ? new PackageManagerInstall(PackageManager.Winget, id, false, folder) : null;
        }
        return null;
    }

    private static string Parent(string path)
    {
        var cut = path.LastIndexOfAny(['\\', '/']);
        return cut > 0 ? path[..cut] : path;
    }

    private static bool SameFolder(string folder, string? other) =>
        !string.IsNullOrWhiteSpace(other)
        && folder.TrimEnd('\\', '/').Equals(other.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);

    /// <summary>Tên gói Scoop: chữ, số, dấu chấm, gạch nối, gạch dưới (không khoảng trắng, không ký tự của shell).</summary>
    [GeneratedRegex("^[A-Za-z0-9][A-Za-z0-9._-]{0,63}$")]
    private static partial Regex ScoopName();

    /// <summary>Mã gói winget: Publisher.Package, chỉ chữ, số, dấu chấm, gạch nối.</summary>
    [GeneratedRegex("^[A-Za-z0-9-]{1,32}(\\.[A-Za-z0-9-]{1,32}){1,7}$")]
    private static partial Regex WingetId();
}
