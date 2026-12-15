// TsuFiles (HD-0214, APP_INTEGRITY.md 2.7.2): sau cập nhật ngầm, app TỰ MỞ LẠI đúng một lần, chỉ khi chính updater của app gây ra.
namespace TsuFiles.Setup.Installation;

public static class UpdateRelaunch
{
    /// <summary>
    /// Chương trình Setup mở khi cài xong (null: không mở). Trình hướng dẫn và cài mới giữ như cũ. Cập nhật ngầm chỉ mở lại
    /// khi updater của app chạy Setup (<paramref name="relaunchRequested"/>, cờ /RELAUNCH) hoặc Setup đã đóng TsuFiles đang
    /// chạy (updater của bản trước cờ này luôn để app chạy); winget, Scoop, người dùng tự chạy Setup khi app đang tắt ⇒ không bật app.
    /// </summary>
    public static LaunchRequest? Plan(InstallResult? result, bool silent, bool relaunchRequested)
    {
        if (result is not { Succeeded: true, Launch: { } launch })
            return null;
        if (!silent || !result.Update)
            return launch;
        return relaunchRequested || result.ClosedApp ? launch : null;
    }
}
