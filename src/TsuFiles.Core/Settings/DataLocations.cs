// TsuFiles (CN2b, phiếu DP-0003, bộ quy ước INSTALL_LOCATIONS.md mục 2): thư mục dữ liệu, nhật ký và engine đã tải.
//
// Windows (từ bản sau 2.4.1):
//   %APPDATA%\TsuMIND\TsuFiles                    dữ liệu người dùng (cài đặt, preset, lịch sử) - theo người dùng sang máy khác
//   %LOCALAPPDATA%\TsuMIND\TsuFiles\Logs          nhật ký (xoá được bất cứ lúc nào)
//   %LOCALAPPDATA%\TsuMIND\TsuFiles\Data\engines  engine đã tải (vài GB, gắn với máy: không để trong %APPDATA% roaming)
// Bản 2.4.1 dùng %APPDATA%\TsuFiles (cả nhật ký trong "logs") và %LOCALAPPDATA%\TsuFiles\engines; LegacyDataMigration
// chép/chuyển sang một lần.
//
// Linux, macOS đang tạm dừng (ADR-0008): giữ chỗ của bản 2.4.1 (không đổi vị trí khi không phát hành được bản kiểm thử).
// Mọi đường dẫn lấy từ Environment.GetFolderPath, không ghép cứng.

namespace TsuFiles.Core.Settings;

public static class DataLocations
{
    /// <summary>Thư mục nhà phát hành chung của hệ sinh thái (INSTALL_LOCATIONS.md mục 1 điểm 4).</summary>
    public const string PublisherFolderName = "TsuMIND";

    /// <summary>Thư mục nhật ký trong thư mục cục bộ của sản phẩm (Windows).</summary>
    public const string LogsFolderName = "Logs";

    /// <summary>Tên thư mục nhật ký trong thư mục dữ liệu (bản 2.4.1, Linux/macOS, TSUFILES_DATA_DIR).</summary>
    public const string LegacyLogsFolderName = "logs";

    /// <summary>Thư mục engine đã tải trong thư mục dữ liệu riêng của máy hay trong TSUFILES_DATA_DIR.</summary>
    public const string EnginesFolderName = "engines";

    /// <summary>Có dùng bố cục TsuMIND\TsuFiles (Windows) trên máy này không.</summary>
    public static bool UsesPublisherLayout => OperatingSystem.IsWindows();

    /// <summary>%APPDATA%\TsuMIND\TsuFiles (Windows) hoặc &lt;ApplicationData&gt;/TsuFiles.</summary>
    public static string UserDataFolder(string appData, bool publisherLayout) =>
        publisherLayout
            ? Path.Combine(appData, PublisherFolderName, ForkDefaults.DataFolderName)
            : LegacyUserDataFolder(appData);

    /// <summary>Thư mục dữ liệu của bản 2.4.1: &lt;ApplicationData&gt;/TsuFiles.</summary>
    public static string LegacyUserDataFolder(string appData) => Path.Combine(appData, ForkDefaults.DataFolderName);

    /// <summary>%LOCALAPPDATA%\TsuMIND\TsuFiles\Logs (Windows) hoặc thư mục "logs" trong thư mục dữ liệu.</summary>
    public static string LogFolder(string appData, string localAppData, bool publisherLayout) =>
        publisherLayout
            ? Path.Combine(localAppData, PublisherFolderName, ForkDefaults.DataFolderName, LogsFolderName)
            : Path.Combine(LegacyUserDataFolder(appData), LegacyLogsFolderName);

    /// <summary>%LOCALAPPDATA%\TsuMIND\TsuFiles\Data\engines (Windows) hoặc &lt;LocalApplicationData&gt;/TsuFiles/engines.</summary>
    public static string EnginesFolder(string localAppData, bool publisherLayout) =>
        publisherLayout
            ? Path.Combine(localAppData, PublisherFolderName, ForkDefaults.DataFolderName, "Data", EnginesFolderName)
            : LegacyEnginesFolder(localAppData);

    /// <summary>Engine đã tải của bản 2.4.1: &lt;LocalApplicationData&gt;/TsuFiles/engines.</summary>
    public static string LegacyEnginesFolder(string localAppData) =>
        Path.Combine(localAppData, ForkDefaults.DataFolderName, EnginesFolderName);

    /// <summary>
    /// Thư mục dữ liệu dùng được ngay: chỗ mới, hoặc chỗ của bản 2.4.1 khi lần chép chưa xong (chỗ mới chưa có mà chỗ cũ
    /// có). Nhờ vậy ứng dụng không ghi gì vào chỗ mới trước khi chép đủ, và lần chạy sau vẫn chép được (mục 6 điểm 1:
    /// chỉ chép khi chỗ mới trống).
    /// </summary>
    public static string ResolveUserDataFolder(string appData, bool publisherLayout)
    {
        var current = UserDataFolder(appData, publisherLayout);
        if (!publisherLayout || Directory.Exists(current))
            return current;
        var legacy = LegacyUserDataFolder(appData);
        return Directory.Exists(legacy) ? legacy : current;
    }

    internal static string AppData => Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

    internal static string LocalAppData => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
}
