// TsuFiles: đưa dữ liệu của bản đã cài sang thư mục hiện tại, một lần, lúc ứng dụng hoặc dòng lệnh khởi động (trước khi
// có gì ghi vào thư mục mới). Hai đợt, chạy nối nhau:
//
// 1. ADR-0003 T3b (bản 2.4.1): tên cũ "Filee" -> "TsuFiles", CHUYỂN:
//      %APPDATA%\Filee             -> %APPDATA%\TsuFiles            (cài đặt, preset, lịch sử, nhật ký)
//      %LOCALAPPDATA%\Filee\engines -> thư mục engine hiện tại       (engine đã tải, có thể vài GB)
// 2. CN2b (Windows, INSTALL_LOCATIONS.md mục 6, xem DataLocations): thư mục nhà phát hành TsuMIND:
//      %APPDATA%\TsuFiles -> %APPDATA%\TsuMIND\TsuFiles: CHÉP (không chuyển), chỉ khi chỗ mới chưa có; chép vào thư mục
//        tạm cạnh đó, kiểm đủ (cùng danh sách tệp, cùng cỡ), ghi dấu (MarkerFileName), rồi đổi tên một lần.
//        Chỗ cũ giữ nguyên tới TM11 (TSUMIND_MIGRATION.md 0.5, D-10). Nhật ký ("logs") không chép: nhật ký mới ghi ở
//        %LOCALAPPDATA%\TsuMIND\TsuFiles\Logs. Chép hỏng thì ứng dụng dùng tiếp chỗ cũ (DataLocations.ResolveUserDataFolder)
//        và lần chạy sau chép lại.
//      %LOCALAPPDATA%\TsuFiles\engines -> %LOCALAPPDATA%\TsuMIND\TsuFiles\Data\engines: CHUYỂN (vài GB, cùng ổ: đổi tên thư
//        mục thay vì chép đôi; đổi tên lỗi thì chuyển từng mục, mục chưa chuyển được ở lại cho lần sau). Engine tải lại
//        được, không phải dữ liệu người dùng, nên không cần giữ bản ở chỗ cũ.
// (macOS/Linux: chỉ đợt 1, cùng hai thư mục theo Environment.SpecialFolder.) Tệp làm việc tạm (WorkFolders) không chuyển.
//
// Cách chuyển an toàn khi chạy lặp lại hay chạy song song (ứng dụng và dòng lệnh cùng lúc):
// - thư mục mới chưa có: đổi tên cả thư mục (một thao tác, cùng ổ đĩa);
// - thư mục mới đã có (lần trước dở dang, hoặc bị khóa tệp): gộp từng mục còn thiếu; mục trùng tên thì chỗ mới giữ
//   nguyên và bản cũ ở lại chỗ cũ (không xóa dữ liệu nào);
// - chỗ cũ trống thì xóa. Không bao giờ ném ngoại lệ: dữ liệu cũ còn nguyên ở chỗ cũ nếu không chuyển được.
// - chép (đợt 2): mỗi tiến trình chép vào thư mục tạm riêng; tiến trình đổi tên sau thấy chỗ mới đã có thì bỏ bản của mình.
// TSUFILES_DATA_DIR (bản sao phát triển/kiểm thử) thì không chuyển gì.

namespace TsuFiles.Core.Settings;

public static class LegacyDataMigration
{
    /// <summary>Kết quả cho một thư mục.</summary>
    public enum Outcome
    {
        /// <summary>Không có dữ liệu cũ.</summary>
        NothingToDo,

        /// <summary>Đã đổi tên cả thư mục.</summary>
        Moved,

        /// <summary>Đã gộp vào thư mục mới có sẵn; mọi mục đã sang chỗ mới.</summary>
        Merged,

        /// <summary>Còn mục không chuyển được (đang bị khóa, không có quyền): để lại ở chỗ cũ, lần chạy sau thử lại.</summary>
        Partial,

        /// <summary>Đã chép đủ sang chỗ mới; chỗ cũ giữ nguyên.</summary>
        Copied,
    }

    /// <summary>Dấu "đã chép từ bản 2.4.1" trong thư mục dữ liệu mới (dòng đầu: thư mục nguồn; dòng hai: thời điểm UTC).</summary>
    public const string MarkerFileName = ".tsumind-chep-tu-2.4.1";

    /// <summary>Tiền tố thư mục tạm của lần chép (cạnh thư mục mới, cùng ổ đĩa).</summary>
    internal const string StagingPrefix = ".TsuFiles-dang-chep-";

    /// <summary>Thư mục tạm cũ hơn từng này là của lần chép bị ngắt: xoá.</summary>
    private static readonly TimeSpan StaleStaging = TimeSpan.FromHours(1);

    /// <summary>Thư mục cũ và mới của một lần chuyển.</summary>
    public sealed record Step(string From, string To, Outcome Outcome);

    /// <summary>
    /// Chuyển/chép dữ liệu người dùng và engine đã tải sang thư mục hiện tại. Gọi đầu tiên trong Main của ứng dụng và
    /// dòng lệnh. Trả về các bước đã làm (để ghi nhật ký khi đã có logger).
    /// </summary>
    public static IReadOnlyList<Step> Run()
    {
        if (UserDataStore.OverrideDirectory is not null)
            return [];
        return Run(DataLocations.AppData, DataLocations.LocalAppData, DataLocations.UsesPublisherLayout);
    }

    /// <summary>Như <see cref="Run()"/> với thư mục gốc chỉ định (kiểm thử); <paramref name="publisherLayout"/> = Windows.</summary>
    public static IReadOnlyList<Step> Run(string appData, string localAppData, bool publisherLayout = false)
    {
        var steps = new List<Step>();
        if (!string.IsNullOrEmpty(appData))
        {
            var from = Path.Combine(appData, ForkDefaults.LegacyDataFolderName);
            var to = DataLocations.LegacyUserDataFolder(appData);
            var renamed = MoveFolder(from, to);
            steps.Add(new Step(from, to, renamed));
            // Đợt 1 còn dở (tệp bị khóa): chưa chép, kẻo phần còn ở thư mục cũ không bao giờ sang chỗ mới.
            if (publisherLayout && renamed != Outcome.Partial)
            {
                var target = DataLocations.UserDataFolder(appData, publisherLayout: true);
                steps.Add(new Step(to, target, CopyFolder(to, target, DataLocations.LegacyLogsFolderName)));
            }
        }
        if (!string.IsNullOrEmpty(localAppData))
        {
            var engines = DataLocations.EnginesFolder(localAppData, publisherLayout);
            var oldRoot = Path.Combine(localAppData, ForkDefaults.LegacyDataFolderName);
            steps.Add(new Step(Path.Combine(oldRoot, DataLocations.EnginesFolderName), engines,
                MoveFolder(Path.Combine(oldRoot, DataLocations.EnginesFolderName), engines)));
            DeleteIfEmpty(oldRoot);
            if (publisherLayout)
            {
                var previous = DataLocations.LegacyEnginesFolder(localAppData);
                steps.Add(new Step(previous, engines, MoveFolder(previous, engines)));
                DeleteIfEmpty(Path.GetDirectoryName(previous)!);
            }
        }
        return steps.Where(s => s.Outcome != Outcome.NothingToDo).ToList();
    }

    /// <summary>
    /// Chép <paramref name="from"/> sang <paramref name="to"/> khi <paramref name="to"/> chưa có hoặc trống (xem chú thích
    /// đầu tệp); bỏ qua thư mục con <paramref name="skip"/> ở gốc. Chỗ cũ không bị đụng tới.
    /// </summary>
    internal static Outcome CopyFolder(string from, string to, string? skip = null)
    {
        string? staging = null;
        try
        {
            if (!Directory.Exists(from) || SameFolder(from, to))
                return Outcome.NothingToDo;
            if (Directory.Exists(to))
            {
                if (Directory.EnumerateFileSystemEntries(to).Any())
                    return Outcome.NothingToDo;
                Directory.Delete(to);
            }
            else if (File.Exists(to))
            {
                return Outcome.NothingToDo;
            }
            var parent = Path.GetDirectoryName(to)!;
            Directory.CreateDirectory(parent);
            DeleteStaleStaging(parent);
            staging = Path.Combine(parent, StagingPrefix + Guid.NewGuid().ToString("N"));
            CopyTree(new DirectoryInfo(from), staging, skip);
            if (!SameContent(from, staging, skip))
                return Outcome.Partial;
            File.WriteAllText(Path.Combine(staging, MarkerFileName),
                $"{Path.GetFullPath(from)}\n{DateTime.UtcNow:yyyy-MM-ddTHH:mm:ssZ}\n");
            try
            {
                Directory.Move(staging, to);
                staging = null;
                return Outcome.Copied;
            }
            catch (IOException) when (Directory.Exists(to))
            {
                // Tiến trình kia (ứng dụng hay dòng lệnh) vừa chép xong trước: dùng bản của nó.
                return Outcome.NothingToDo;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException
                                       or NotSupportedException)
        {
            return Outcome.Partial;
        }
        finally
        {
            if (staging is not null)
                DeleteTree(staging);
        }
    }

    /// <summary>Chép cây thư mục; liên kết tượng trưng không đi theo (bỏ qua: bản 2.4.1 không tạo liên kết nào).</summary>
    private static void CopyTree(DirectoryInfo source, string target, string? skip)
    {
        Directory.CreateDirectory(target);
        foreach (var entry in source.EnumerateFileSystemInfos())
        {
            if (entry.LinkTarget is not null)
                continue;
            if (entry is DirectoryInfo dir)
            {
                if (skip is not null && string.Equals(dir.Name, skip, StringComparison.OrdinalIgnoreCase))
                    continue;
                CopyTree(dir, Path.Combine(target, dir.Name), null);
            }
            else if (entry is FileInfo file)
            {
                file.CopyTo(Path.Combine(target, file.Name), overwrite: false);
            }
        }
    }

    /// <summary>Hai cây có cùng danh sách tệp (đường dẫn tương đối) và cùng cỡ từng tệp.</summary>
    private static bool SameContent(string source, string copy, string? skip)
    {
        static Dictionary<string, long> List(string root, string? skip)
        {
            var result = new Dictionary<string, long>(StringComparer.Ordinal);
            var options = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                AttributesToSkip = FileAttributes.ReparsePoint,
                IgnoreInaccessible = false,
            };
            foreach (var file in new DirectoryInfo(root).EnumerateFiles("*", options))
            {
                var relative = Path.GetRelativePath(root, file.FullName);
                if (skip is not null && relative.StartsWith(skip + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    continue;
                result[relative] = file.Length;
            }
            return result;
        }

        var a = List(source, skip);
        var b = List(copy, null);
        return a.Count == b.Count && a.All(pair => b.TryGetValue(pair.Key, out var length) && length == pair.Value);
    }

    private static void DeleteStaleStaging(string parent)
    {
        foreach (var dir in new DirectoryInfo(parent).EnumerateDirectories(StagingPrefix + "*"))
        {
            if (DateTime.UtcNow - dir.CreationTimeUtc > StaleStaging)
                DeleteTree(dir.FullName);
        }
    }

    private static void DeleteTree(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Lần sau (DeleteStaleStaging).
        }
    }

    /// <summary>Chuyển <paramref name="from"/> sang <paramref name="to"/> (xem chú thích đầu tệp).</summary>
    internal static Outcome MoveFolder(string from, string to)
    {
        try
        {
            if (!Directory.Exists(from) || SameFolder(from, to))
                return Outcome.NothingToDo;
            if (!Directory.Exists(to) && !File.Exists(to))
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                    Directory.Move(from, to);
                    return Outcome.Moved;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // Một tệp bên trong đang mở (Windows), khác ổ đĩa, hoặc tiến trình kia vừa tạo thư mục mới: gộp.
                    if (!Directory.Exists(from))
                        return Directory.Exists(to) ? Outcome.Moved : Outcome.NothingToDo;
                }
            }
            var complete = Merge(from, to);
            DeleteIfEmpty(from);
            return complete && !Directory.Exists(from) ? Outcome.Merged : Outcome.Partial;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException
                                       or NotSupportedException)
        {
            return Outcome.Partial;
        }
    }

    /// <summary>Đưa từng mục của <paramref name="from"/> còn thiếu ở <paramref name="to"/> sang; true khi không sót mục nào.</summary>
    private static bool Merge(string from, string to)
    {
        Directory.CreateDirectory(to);
        var complete = true;
        foreach (var entry in new DirectoryInfo(from).EnumerateFileSystemInfos())
        {
            var target = Path.Combine(to, entry.Name);
            try
            {
                // Liên kết tượng trưng: chuyển chính liên kết, không đi theo nó.
                if (entry is DirectoryInfo dir && entry.LinkTarget is null)
                {
                    if (Directory.Exists(target))
                    {
                        complete &= Merge(dir.FullName, target);
                        DeleteIfEmpty(dir.FullName);
                    }
                    else if (!File.Exists(target))
                    {
                        dir.MoveTo(target);
                    }
                    // Chỗ mới có tệp trùng tên thư mục: giữ chỗ mới, để lại chỗ cũ.
                    else complete = false;
                }
                else if (!File.Exists(target) && !Directory.Exists(target))
                {
                    if (entry is FileInfo file) file.MoveTo(target);
                    else ((DirectoryInfo)entry).MoveTo(target);
                }
                // Trùng tên với mục đã có ở chỗ mới: giữ cả hai (không xóa dữ liệu nào), bản cũ ở lại chỗ cũ.
                else complete = false;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                complete = false;
            }
        }
        return complete;
    }

    private static void DeleteIfEmpty(string folder)
    {
        try
        {
            if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any())
                Directory.Delete(folder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Còn bị giữ: lần sau.
        }
    }

    private static bool SameFolder(string a, string b) =>
        string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(a)),
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(b)),
            OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);
}
