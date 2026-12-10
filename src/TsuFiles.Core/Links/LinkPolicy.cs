// TsuFiles (REL1 R2d, phiếu HD-0103): danh sách trắng cho MỌI lối ra ngoài ứng dụng (bộ quy ước PRODUCT_POLICY 3.9, ADR-0030,
// mẫu templates/UNG_HO_VA_MO_NGOAI_APP.md mục 3 điểm 4-7). Danh sách ghim trong mã, không đọc từ tệp, thiết lập hay bản kê:
// một URL tới từ dữ liệu ngoài (bản kê có chữ ký, ghi chú phát hành, tệp nhập) vẫn phải qua đây.
//
// Chỉ https, cổng 443, không thông tin đăng nhập, máy chủ khớp đúng:
//   - tsumind.com và *.tsumind.com (so theo nhãn, không so chuỗi con);
//   - github.com với đường dẫn bắt đầu /tsumind-org/;
//   - vài trang tài liệu cố định của phông chữ (ADR-0011 của repo): learn.microsoft.com/en-us/typography/font-list/...,
//     fonts.google.com/, support.apple.com/en-us/108939, github.com/pravins/lohit.
// TsuFiles không có trên cửa hàng nào có scheme riêng (không applicationId Play, không mã Microsoft Store) nên mọi scheme cửa
// hàng (market:, ms-windows-store:) trượt như mọi scheme khác.

using System.Diagnostics.CodeAnalysis;

namespace TsuFiles.Core.Links;

public static class LinkPolicy
{
    private const string EcosystemHost = "tsumind.com";

    /// <summary>Đường dẫn GitHub được mở: repo của tổ chức TsuMIND.</summary>
    private const string GitHubOrgPrefix = "/tsumind-org/";

    /// <summary>Trang tài liệu phông chữ cố định (ADR-0011): máy chủ và tiền tố đường dẫn (hoặc đường dẫn đúng bằng).</summary>
    private static readonly (string Host, string Path, bool Prefix)[] FontPages =
    [
        ("learn.microsoft.com", "/en-us/typography/font-list/", true),
        ("fonts.google.com", "/", false),
        ("support.apple.com", "/en-us/108939", false),
        ("github.com", "/pravins/lohit", false),
        ("github.com", "/pravins/lohit/", true),
    ];

    /// <summary>
    /// True khi <paramref name="raw"/> được phép mở; <paramref name="uri"/> là đối tượng đã phân tích, và nơi mở `MUST` dùng
    /// <see cref="Uri.AbsoluteUri"/> của nó (chuỗi tuần tự hoá lại), không dùng chuỗi gốc.
    /// </summary>
    public static bool TryAllow(string? raw, [NotNullWhen(true)] out Uri? uri)
    {
        uri = null;
        if (string.IsNullOrEmpty(raw) || !RawIsClean(raw))
            return false;
        if (!raw.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return false;
        // Phần authority trên CHUỖI GỐC: thư viện chuẩn tự giải mã %74 thành t, và tách userinfo trước khi ta thấy nó.
        var rest = raw["https://".Length..];
        var end = rest.IndexOfAny(['/', '?', '#']);
        var authority = end < 0 ? rest : rest[..end];
        if (authority.Length == 0 || authority.Contains('%') || authority.Contains('@'))
            return false;
        // Đường dẫn: không bước lùi, kể cả dạng đã mã hoá; không mã hoá / và \.
        var tail = end < 0 ? "" : rest[end..];
        if (tail.Contains("..", StringComparison.Ordinal)
            || tail.Contains("%2e", StringComparison.OrdinalIgnoreCase)
            || tail.Contains("%2f", StringComparison.OrdinalIgnoreCase)
            || tail.Contains("%5c", StringComparison.OrdinalIgnoreCase))
            return false;

        if (!Uri.TryCreate(raw, UriKind.Absolute, out var parsed)
            || parsed.Scheme != Uri.UriSchemeHttps
            || parsed.UserInfo.Length > 0
            || parsed.Port != 443
            || parsed.HostNameType != UriHostNameType.Dns)
            return false;
        var host = parsed.Host.ToLowerInvariant();
        if (host.EndsWith('.') || host.Split('.').Any(label => label.Length == 0 || label.StartsWith("xn--", StringComparison.Ordinal)))
            return false;

        var path = parsed.AbsolutePath;
        var allowed = IsEcosystemHost(host)
            || (host == "github.com" && path.StartsWith(GitHubOrgPrefix, StringComparison.Ordinal))
            || FontPages.Any(p => p.Host == host && (p.Prefix ? path.StartsWith(p.Path, StringComparison.Ordinal) : path == p.Path));
        if (!allowed)
            return false;
        uri = parsed;
        return true;
    }

    /// <summary>tsumind.com hoặc tên miền con của nó, so theo nhãn: tsumind.com.evil.vn và eviltsumind.com trượt.</summary>
    private static bool IsEcosystemHost(string host) =>
        host == EcosystemHost || host.EndsWith("." + EcosystemHost, StringComparison.Ordinal);

    /// <summary>Không ký tự điều khiển, khoảng trắng, \ hay ký tự ngoài ASCII (chặn tên miền đồng hình, xuống dòng chèn lệnh).</summary>
    private static bool RawIsClean(string raw)
    {
        foreach (var c in raw)
        {
            if (c <= ' ' || c >= 0x7F || c == '\\')
                return false;
        }
        return true;
    }

    /// <summary>
    /// Dòng log cục bộ cho một URL bị từ chối: chỉ scheme và máy chủ, cắt 100 ký tự (URL từ tệp nhập có thể chứa dữ liệu
    /// người dùng ở đường dẫn hay tham số).
    /// </summary>
    public static string LogLabel(string? raw)
    {
        if (string.IsNullOrEmpty(raw))
            return "(rỗng)";
        var scheme = raw.IndexOf(':') is var colon and > 0 ? raw[..colon] : "?";
        var host = "";
        var slashes = raw.IndexOf("//", StringComparison.Ordinal);
        if (slashes >= 0)
        {
            var rest = raw[(slashes + 2)..];
            var end = rest.IndexOfAny(['/', '?', '#']);
            host = end < 0 ? rest : rest[..end];
            // Phần trước @ có thể là thông tin đăng nhập: không ghi.
            if (host.LastIndexOf('@') is var at and >= 0)
                host = host[(at + 1)..];
        }
        var label = new string((scheme + "://" + host).Select(c => c < ' ' || c == 0x7F ? '?' : c).ToArray());
        return label.Length > 100 ? label[..100] : label;
    }
}
