// TsuFiles (Phase REL1 R2, APP_INTEGRITY.md 2.1): chữ ký tách của bản kê phiên bản chung - cùng định dạng tsumind.com ký và
// tsudisk kiểm (TsuDisk.Core/Integrity/DetachedJws.cs).

using System.Buffers.Text;
using System.Text;
using System.Text.Json;
using Ed25519 = Org.BouncyCastle.Math.EC.Rfc8032.Ed25519;

namespace TsuFiles.Core.Updates;

public enum JwsCheck
{
    Ok,
    Malformed,
    UnsupportedAlgorithm,
    UnknownKey,
    BadSignature,
}

/// <summary>
/// JWS compact tách nội dung (RFC 7515 phụ lục F): <c>&lt;b64url(header)&gt;..&lt;b64url(chữ ký)&gt;</c>, header
/// <c>{"alg":"EdDSA","kid":...}</c>. Chữ ký Ed25519 trên <c>header gốc + "." + b64url(BYTE TẢI VỀ)</c> - không phân tích rồi
/// tuần tự hoá lại. Chỉ nhận <c>EdDSA</c>; header có tham số lạ (<c>crit</c>, <c>b64</c>, <c>jwk</c>...) hoặc khoá trùng ⇒
/// từ chối (không để kẻ tấn công chọn khoá hay thuật toán).
/// </summary>
public static class DetachedJws
{
    public const int MaxLength = 1024;
    private const int SignatureSize = 64;
    private const int PublicKeySize = 32;
    private static readonly HashSet<string> AllowedHeader = new(StringComparer.Ordinal) { "alg", "kid", "typ" };

    public static JwsCheck Verify(ReadOnlySpan<byte> payload, string? compact, IReadOnlyDictionary<string, ReadOnlyMemory<byte>> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        if (string.IsNullOrEmpty(compact))
            return JwsCheck.Malformed;
        compact = compact.TrimEnd(' ', '\t', '\r', '\n');
        if (compact.Length is 0 or > MaxLength)
            return JwsCheck.Malformed;

        var parts = compact.Split('.');
        if (parts.Length != 3 || parts[1].Length != 0 || parts[0].Length == 0 || parts[2].Length == 0)
            return JwsCheck.Malformed;
        if (!TryReadHeader(parts[0], out var alg, out var kid))
            return JwsCheck.Malformed;
        if (!string.Equals(alg, "EdDSA", StringComparison.Ordinal))
            return JwsCheck.UnsupportedAlgorithm;
        if (kid is null || !keys.TryGetValue(kid, out var key) || key.Length != PublicKeySize)
            return JwsCheck.UnknownKey;
        if (Decode(parts[2]) is not { Length: SignatureSize } signature)
            return JwsCheck.Malformed;

        var input = Encoding.ASCII.GetBytes(parts[0] + "." + Base64Url.EncodeToString(payload));
        bool ok;
        try
        {
            ok = Ed25519.Verify(signature, 0, key.ToArray(), 0, input, 0, input.Length);
        }
        catch (ArgumentException)
        {
            ok = false;
        }
        return ok ? JwsCheck.Ok : JwsCheck.BadSignature;
    }

    /// <summary>base64url không đệm; null khi sai bảng chữ (kể cả có '=').</summary>
    public static byte[]? Decode(string text)
    {
        if (text.Length == 0 || text.Contains('='))
            return null;
        try
        {
            return Base64Url.DecodeFromChars(text);
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private static bool TryReadHeader(string encoded, out string? alg, out string? kid)
    {
        alg = null;
        kid = null;
        if (Decode(encoded) is not { Length: > 0 and <= 512 } bytes)
            return false;
        try
        {
            using var document = JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = 4 });
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                return false;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (!seen.Add(property.Name) || !AllowedHeader.Contains(property.Name) || property.Value.ValueKind != JsonValueKind.String)
                    return false;
                if (property.Name == "alg")
                    alg = property.Value.GetString();
                else if (property.Name == "kid")
                    kid = property.Value.GetString();
            }
            return alg is not null;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
