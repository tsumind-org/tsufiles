// TsuFiles: cấu hình trung tâm của bản fork Việt hóa.
// Mọi giá trị khác biệt so với repo gốc KnifeLemon/Filee đặt ở đây (hoặc Directory.Build.props cho giá trị lúc build),
// để khi gộp bản mới từ upstream chỉ cần soát một chỗ.

using System.Globalization;
using System.Text;

namespace TsuFiles.Core;

/// <summary>Giá trị mặc định riêng của bản fork TsuFiles.</summary>
public static class ForkDefaults
{
    /// <summary>
    /// Ngôn ngữ duy nhất của sản phẩm (ADR-0021 bộ quy ước, phiếu HD-0018): giao diện, trình cài đặt và dòng lệnh luôn tiếng
    /// Việt, không dò ngôn ngữ hệ điều hành. Lựa chọn cũ đã lưu ("auto", "en", ...) được coi là tiếng Việt khi nạp thiết lập.
    /// Tệp dịch tiếng Anh kế thừa từ upstream vẫn giữ, chỉ làm nguồn dự phòng cho chuỗi thiếu bản dịch.
    /// </summary>
    public const string DefaultLanguage = "vi";

    /// <summary>Ngôn ngữ dự phòng khi thiếu bản dịch một chuỗi: tiếng Anh (bản gốc, luôn đầy đủ).</summary>
    public const string FallbackLanguage = "en";

    /// <summary>
    /// Repo phát hành của bản fork: CHỈ lớp máy (trình cập nhật đọc giá trị build TsuFilesRepositoryUrl; test ForkUpdateTests giữ
    /// hai giá trị khớp nhau). KHÔNG hiện, không mở cho người dùng (PRODUCT_POLICY 3.10, ADR-0036, phiếu HD-0220): lối tải về,
    /// góp ý, báo lỗi dùng <see cref="DownloadPageUrl"/>, <see cref="FeedbackPageUrl"/>.
    /// </summary>
    // GHLINK-MAY: hằng đối chiếu với TsuFilesRepositoryUrl mà trình cập nhật dùng gọi API Release, không hiển thị
    public const string RepositoryUrl = "https://github.com/tsumind-org/tsufiles";

    /// <summary>Nhà phát hành (ECOSYSTEM_IDENTITY mục 2.3): thương hiệu luôn viết thường.</summary>
    public const string PublisherName = "TsuMIND";

    /// <summary>
    /// Tên miền gốc của hệ sinh thái - CHỖ DUY NHẤT trong mã .NET (TM7 B9, D-15; đổi sang tsumind.com 01/12/2026).
    /// Bản đã cài đọc https://files.tsumind.com/phien-ban.json không theo chuyển hướng: đường dẫn đó được miễn 301
    /// (phiếu TMD1, exempt_host_paths của zone tsudev.com) và Worker vẫn phục vụ cả hai tên tới TM11.
    /// </summary>
    public const string EcosystemDomain = "tsumind.com";

    /// <summary>Trang chủ hệ sinh thái TsuMIND; hộp Giới thiệu phải có liên kết mở được tới đây (ECOSYSTEM_IDENTITY 2.3).</summary>
    public const string HomepageUrl = "https://" + EcosystemDomain;

    /// <summary>
    /// Trang sản phẩm (thư mục website/ của repo). Viết đủ tên máy chủ để cổng `check-network-egress.sh` đọc được (bộ quy
    /// ước ADR-0008); test ForkDefaultsTests giữ nó khớp "files." + <see cref="EcosystemDomain"/>.
    /// </summary>
    public const string ProductPageUrl = "https://files.tsumind.com";

    /// <summary>Trang tải về (tệp cài, lệnh winget/Scoop, SHA-256): lối "Tải thủ công", "Ghi chú phát hành", dòng lệnh `update`.</summary>
    public const string DownloadPageUrl = ProductPageUrl + "/download/";

    /// <summary>Trang báo lỗi và góp ý (thư tới contact@tsumind.com; HD-0220 thay GitHub Issues). Mục "#dinh-dang": đề xuất định dạng.</summary>
    public const string FeedbackPageUrl = ProductPageUrl + "/feedback/";

    /// <summary>
    /// Mã sản phẩm ở tham số <c>app=</c> của trang đồng hành chung (bộ quy ước ADR-0030, mẫu UNG_HO_VA_MO_NGOAI_APP mục 2).
    /// </summary>
    public const string SupportSlug = "tsufiles";

    /// <summary>
    /// Trang đồng hành DUY NHẤT của hệ (PRODUCT_POLICY 3.7.5: chỉ tsumind.com nhận ủng hộ). Nút "Đồng hành" ở Cài đặt và Giới thiệu
    /// mở modal "Mời tác giả ly cà phê" rồi modal xác nhận tới đây; không kèm tham số nào khác (không mã cài đặt, phiên bản).
    /// </summary>
    public const string SupportPageUrl = HomepageUrl + "/ung-ho?app=" + SupportSlug;

    /// <summary>Tên hiển thị của ứng dụng (ADR-0003, 12/11/2026: "Filee" -> "tsudev-files" -> "TsuFiles").</summary>
    public const string DisplayName = "TsuFiles";

    /// <summary>
    /// Tên bản 2.4.0-vn.* dùng cho lối tắt (tsudev-files.lnk) và script Nautilus: bản 2.4.1 dọn chúng và dùng
    /// <see cref="DisplayName"/> (ADR-0003 T3b-4).
    /// </summary>
    public const string LegacyInstalledName = "tsudev-files";

    /// <summary>
    /// Số build nguyên, tăng 1 ở MỖI bản phát hành. Bản 2.4.x đã cài so số này với "moiNhat"/"toiThieu" trong
    /// files.tsumind.com/phien-ban.json (đường cũ giữ theo APP_INTEGRITY 2.5, docs/vi/CAP-NHAT-BAT-BUOC.md); từ bản đầu khuôn
    /// YY.M.DDNN, ứng dụng đọc bản kê chung có chữ ký (Updates/VersionManifest.cs) và không còn đọc tệp đó.
    /// 1 = 2.4.0-vn.1 (bản đầu, chưa có cơ chế), 2 = 2.4.1-vn.1, 3 = 26.12.1101 (bản đầu khuôn YY.M.DDNN, Phase REL1),
    /// 4 = 26.12.1201, 5 = 26.12.1401, 6 = 26.12.1601, 7 = 26.12.1602,
    /// 8 = 26.12.2301, 9 = 26.12.2401.
    /// </summary>
    public const int BuildNumber = 9;

    /// <summary>
    /// Bản Filee gốc làm nền (VERSIONING.md 2.3: ghi ở màn Giới thiệu và <c>--version</c>, KHÔNG nhét vào chuỗi phiên bản).
    /// </summary>
    public const string UpstreamBaseVersion = "2.4.0";

    /// <summary>Tên của dự án gốc; còn là tên tệp chạy và khóa registry tới khi T3b đổi xong (ADR-0003).</summary>
    public const string UpstreamName = "Filee";

    /// <summary>
    /// Tên thư mục dữ liệu từ bản 2.4.1 (ADR-0003 T3b): %APPDATA%\TsuFiles (cài đặt, nhật ký), %LOCALAPPDATA%\TsuFiles
    /// (engine đã tải), %TEMP%\TsuFiles và ~/Library/Caches/TsuFiles (tệp làm việc). Bản cũ dùng
    /// <see cref="LegacyDataFolderName"/>; Settings/LegacyDataMigration.cs chuyển sang một lần.
    /// </summary>
    public const string DataFolderName = "TsuFiles";

    /// <summary>Tên thư mục dữ liệu của bản 2.4.0-vn.* và Filee gốc.</summary>
    public const string LegacyDataFolderName = UpstreamName;

    /// <summary>
    /// Định danh ứng dụng (TM7 B8, D-18): bundle macOS (TsuFiles.app, LaunchAgent, dịch vụ Finder) và tên tệp lối tắt
    /// Linux <c>com.tsumind.tsufiles.desktop</c>. Bản 2.4.1-vn.* dùng <see cref="PreviousBundleIdentifier"/>.
    /// </summary>
    public const string BundleIdentifier = "com.tsumind.tsufiles";

    /// <summary>
    /// Định danh của bản 2.4.1-vn.* (trước TM7): bộ cài gỡ bản đó, ứng dụng dọn LaunchAgent và trạng thái dịch vụ Finder
    /// mang tên này ở lần chạy đầu (<see cref="LegacyBundleIdentifiers"/>).
    /// </summary>
    public const string PreviousBundleIdentifier = "com.tsudev.tsufiles"; // TMNC-EXCEPTION: định danh bản 2.4.1-vn.* (B8)

    /// <summary>Mọi định danh cũ, mới nhất trước: dọn ở lần chạy đầu sau khi cập nhật.</summary>
    public static readonly IReadOnlyList<string> LegacyBundleIdentifiers = [PreviousBundleIdentifier, LegacyBundleIdentifier];

    /// <summary>Định danh bundle của Filee.app (2.4.0-vn.* và Filee gốc): bộ cài macOS gỡ bản đó, ứng dụng dọn LaunchAgent cũ.</summary>
    public const string LegacyBundleIdentifier = "com.filee.app";

    /// <summary>Tên thư mục chữ thường kiểu Unix: ~/.cache/tsufiles (bản cũ: ~/.cache/filee).</summary>
    public const string UnixFolderName = "tsufiles";

    /// <summary>
    /// Tiền tố tên tệp phát hành: tsudev-files-&lt;phiên bản&gt;-win-Setup.exe, ... GIỮ NGUYÊN: trình cập nhật của bản
    /// 2.4.0-vn.1 đã cài chỉ nhận tiền tố này (ADR-0003 mục 5).
    /// </summary>
    public const string ReleaseFilePrefix = "tsudev-files";

    /// <summary>
    /// Đổi tên hiển thị trong một đoạn văn bản cho người dùng (bản dịch, tiêu đề cửa sổ, thông báo dòng lệnh).
    /// Chỉ thay chữ "Filee" đứng riêng; giữ nguyên các định danh: tên tệp (Filee.exe, Filee.app), đường dẫn
    /// (%APPDATA%\Filee, KnifeLemon/Filee), "Filee Donut" (tiêu đề cửa sổ mà luật KWin/Hyprland dựa vào) và chữ
    /// thường "filee" (lệnh dòng lệnh). Ghép từ kiểu tiếng Đức "Filee-Erweiterung" vẫn được đổi.
    /// </summary>
    /// <remarks>
    /// Bộ quét ký tự một lượt, O(n), không cấp phát khi không có gì để đổi, không bao giờ ném ngoại lệ. Trước đây là
    /// regex có giới hạn 100 ms: khi máy bận (khởi động lạnh, JIT) đồng hồ vượt giới hạn dù mẫu tuyến tính, và
    /// RegexMatchTimeoutException làm sập ứng dụng, Setup hay dòng lệnh (`filee help engines`). Quy tắc giữ đúng mẫu cũ
    /// <c>(?&lt;![A-Za-z0-9_.\\/%@~-])TsuFiles(?![A-Za-z0-9_\\/@]|\.(?:exe|app|lnk|sh|cmd|json|txt)\b| Donut)</c>;
    /// ForkBrandingTests so kết quả với chính mẫu đó trên mọi bản dịch và chuỗi ngẫu nhiên.
    /// </remarks>
    public static string Brand(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        var at = text.IndexOf(UpstreamName, StringComparison.Ordinal);
        if (at < 0) return text;

        StringBuilder? result = null;
        var copied = 0;
        for (; at >= 0; at = text.IndexOf(UpstreamName, at + 1, StringComparison.Ordinal))
        {
            if (!IsDisplayWord(text, at)) continue;
            result ??= new StringBuilder(text.Length + 16);
            result.Append(text, copied, at - copied).Append(DisplayName);
            copied = at + UpstreamName.Length;
            at = copied - 1;   // "Filee" không tự chồng lên chính nó; quét tiếp sau chữ vừa thay
        }
        if (result is null) return text;
        return result.Append(text, copied, text.Length - copied).ToString();
    }

    private static readonly string[] IdentifierExtensions = ["exe", "app", "lnk", "sh", "cmd", "json", "txt"];

    /// <summary>"TsuFiles" tại <paramref name="at"/> là chữ hiển thị (đổi được), không phải một phần của định danh.</summary>
    private static bool IsDisplayWord(string text, int at)
    {
        // Đứng ngay sau chữ/số ASCII, "_", ".", "\", "/", "%", "@", "~", "-": thuộc định danh hoặc đường dẫn.
        if (at > 0)
        {
            var before = text[at - 1];
            if (char.IsAsciiLetterOrDigit(before) || before is '_' or '.' or '\\' or '/' or '%' or '@' or '~' or '-')
                return false;
        }
        var after = at + UpstreamName.Length;
        if (after >= text.Length) return true;
        var next = text[after];
        if (char.IsAsciiLetterOrDigit(next) || next is '_' or '\\' or '/' or '@') return false;
        if (next == ' ' && string.CompareOrdinal(text, after, " Donut", 0, 6) == 0) return false;
        if (next == '.')
        {
            foreach (var ext in IdentifierExtensions)
            {
                var end = after + 1 + ext.Length;
                if (end <= text.Length && string.CompareOrdinal(text, after + 1, ext, 0, ext.Length) == 0
                    && (end == text.Length || !IsRegexWordChar(text[end])))
                    return false;
            }
        }
        return true;
    }

    /// <summary>Ký tự "chữ" khi .NET xét ranh giới \b: chữ cái (L), dấu kết hợp (Mn), chữ số (Nd), nối (Pc), ZWNJ, ZWJ.</summary>
    private static bool IsRegexWordChar(char c) => c is '\u200C' or '\u200D' || CharUnicodeInfo.GetUnicodeCategory(c) switch
    {
        UnicodeCategory.UppercaseLetter or UnicodeCategory.LowercaseLetter or UnicodeCategory.TitlecaseLetter
            or UnicodeCategory.ModifierLetter or UnicodeCategory.OtherLetter or UnicodeCategory.NonSpacingMark
            or UnicodeCategory.DecimalDigitNumber or UnicodeCategory.ConnectorPunctuation => true,
        _ => false,
    };
}
