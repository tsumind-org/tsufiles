// TsuFiles (Phase CN2c-3, APP_INTEGRITY.md mục 2.7 bước 5): bản cập nhật ngầm (/VERYSILENT /SUPPRESSMSGBOXES, do ứng dụng
// tự chạy) thất bại sau khi Setup đã đóng TsuFiles thì không còn ai báo cho người dùng. Setup để lại dấu `.update-failed`
// trong thư mục dữ liệu rồi mở lại bản cũ; bản cũ đọc dấu bằng UpdateService.CheckPendingFailure và hiện câu lỗi kèm
// Thử lại + Tải thủ công. Cùng định dạng với nhánh Linux của UpdateService: một dòng là đường dẫn nhật ký.

using TsuFiles.Core.Settings;
using TsuFiles.Setup.Platform;

namespace TsuFiles.Setup.Installation;

public static class UpdateFailureMarker
{
    public const string FileName = ".update-failed";

    /// <summary>
    /// Thư mục dữ liệu bản cũ đọc: TSUFILES_DATA_DIR khi có (<paramref name="overrideFolder"/>), không thì thư mục của
    /// người dùng (bản 2.4.1 chưa chép sang chỗ mới thì vẫn là chỗ cũ, như <see cref="DataLocations.ResolveUserDataFolder"/>).
    /// </summary>
    public static string FolderFor(SetupPaths paths, string? overrideFolder) =>
        overrideFolder ?? DataLocations.ResolveUserDataFolder(paths.AppData, publisherLayout: true);

    /// <summary>Ghi dấu (qua tệp tạm rồi đổi tên, như nhánh Linux). Lỗi ghi chỉ vào nhật ký: bản cũ vẫn được mở lại.</summary>
    /// <returns>Đường dẫn dấu, hoặc null khi không ghi được.</returns>
    public static string? Write(string dataFolder, string? logFile, SetupLog log)
    {
        var marker = Path.Combine(dataFolder, FileName);
        var temporary = marker + ".tmp";
        try
        {
            Directory.CreateDirectory(dataFolder);
            File.WriteAllText(temporary, (logFile ?? "") + "\n");
            File.Move(temporary, marker, overwrite: true);
            log.Info($"Left {marker} for TsuFiles to say the update failed");
            return marker;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log.Warn($"Could not write {marker}: {ex.Message}");
            try
            {
                File.Delete(temporary);
            }
            catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException)
            {
            }
            return null;
        }
    }
}
