// TsuFiles (Phase REL1 R2, APP_INTEGRITY.md 2.1): địa chỉ và khoá công khai của bản kê phiên bản chung, GHIM lúc dựng.

namespace TsuFiles.Core.Updates;

/// <summary>
/// Không có biến môi trường, tham số hay cài đặt nào đổi được địa chỉ hoặc khoá (đó là đường bỏ qua cổng). Giá trị <c>x</c>
/// chép từ <c>https://tsumind.com/.well-known/tsudev/versions-jwks.json</c> (đối chiếu tay 09/12/2026, trùng tsudisk); test
/// không gọi mạng nên không đối chiếu tự động - mỗi lần xoay khoá đối chiếu lại tay. Xoay khoá: phát hành bản ghim CẢ khoá cũ và khoá mới trước, rồi tsumind.com
/// mới chuyển ký; khoá cũ gỡ ở bản sau khi tsumind.com báo đã chuyển (cùng lịch với tsudisk, phiếu XK-0001 của tsumind).
/// </summary>
public static class ManifestKeys
{
    public const string ManifestUrl = "https://tsumind.com/.well-known/tsudev/versions.json";
    public const string SignatureUrl = "https://tsumind.com/.well-known/tsudev/versions.json.sig";

    /// <summary>Mã sản phẩm trong bản kê.</summary>
    public const string Product = "tsufiles";

    /// <summary><c>kid</c> → khoá công khai Ed25519 32 byte (giá trị <c>x</c> của JWK).</summary>
    public static IReadOnlyDictionary<string, ReadOnlyMemory<byte>> Production { get; } =
        new Dictionary<string, ReadOnlyMemory<byte>>(StringComparer.Ordinal)
        {
            // Khoá đang ký bản kê (09/12/2026). Đã có khoá thay (dưới); gỡ khi tsumind.com chuyển ký xong.
            ["tsu-versions-2026"] = Key("ld1fFoBdWmYU_iTKEq8_0x-0KBWOo2U2KJIVLL8TVBI"),
            // Khoá mới (xoay 05/12/2026) - ghim TRƯỚC khi tsumind.com chuyển ký.
            ["tsu-versions-2026b"] = Key("6WL-wocmhJK_ULIwy9UUcedAKT5jJZ3tEIliytVk4q0"),
        };

    private static ReadOnlyMemory<byte> Key(string x) =>
        DetachedJws.Decode(x) is { Length: 32 } key ? key : throw new InvalidOperationException("Khoá ghim sai độ dài");
}
