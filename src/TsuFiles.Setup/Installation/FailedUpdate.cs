// TsuFiles (Phase CN2c-3, APP_INTEGRITY.md mục 2.7 bước 5): Setup làm gì khi bản cập nhật ngầm thất bại sau khi đã đóng
// TsuFiles - mở lại bản cũ, và khi không được hiện hộp thoại (/SUPPRESSMSGBOXES: cập nhật do ứng dụng chạy) để lại dấu
// `.update-failed` cho bản cũ tự báo. Bản Setup nâng quyền KHÔNG ghi dấu vào thư mục của người dùng (thư mục người dùng ghi
// được: liên kết tượng trưng có thể lái lần ghi của tiến trình quản trị; UAC có thể là tài khoản khác): nó ghi yêu cầu vào
// /LAUNCHFILE và Setup không nâng quyền đã khởi chạy nó tự ghi dấu, tự mở bản cũ.

namespace TsuFiles.Setup.Installation;

public static class FailedUpdate
{
    /// <summary>Dòng thứ ba của /LAUNCHFILE: cập nhật thất bại, Setup không nâng quyền ghi dấu.</summary>
    public const string LaunchFileFlag = "update-failed";

    /// <summary>Có ghi dấu không, mở chương trình nào (null: không mở).</summary>
    public static (bool LeaveMarker, LaunchRequest? Reopen) Plan(InstallResult? result, bool silent, bool canShowMessages)
    {
        if (result is not { Succeeded: false, ClosedApp: true } || !silent)
            return (false, null);
        return (!canShowMessages, result.Reopen);
    }

    /// <summary>Nội dung /LAUNCHFILE: chương trình + tham số (trống khi không mở), thêm cờ khi cần ghi dấu.</summary>
    public static string[] LaunchFileLines(LaunchRequest? launch, bool updateFailed) =>
        updateFailed
            ? [launch?.Executable ?? "", launch?.Arguments ?? "", LaunchFileFlag]
            : [launch?.Executable ?? "", launch?.Arguments ?? ""];

    /// <summary>
    /// Đọc /LAUNCHFILE do bản nâng quyền ghi: chỉ mở TsuFiles.exe (hoặc Filee.exe của 2.4.0-vn.*) có thật; cờ chỉ đúng nguyên văn.
    /// </summary>
    public static (LaunchRequest? Launch, bool UpdateFailed) ReadLaunchFile(IReadOnlyList<string> lines)
    {
        var updateFailed = lines.Count >= 3 && lines[2] == LaunchFileFlag;
        var launch = lines.Count >= 1 && lines[0].Length > 0 && Path.IsPathFullyQualified(lines[0])
                     && SetupNames.IsAppExe(lines[0]) && File.Exists(lines[0])
            ? new LaunchRequest(lines[0], lines.Count > 1 ? lines[1] : "")
            : null;
        return (launch, updateFailed);
    }
}
