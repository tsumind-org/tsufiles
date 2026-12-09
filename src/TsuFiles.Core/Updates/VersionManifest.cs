// TsuFiles (Phase REL1 R2, APP_INTEGRITY.md 2.1, 2.1.1, 2.6): bản kê phiên bản chung của hệ TsuMIND, đọc SAU khi kiểm chữ ký.

using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace TsuFiles.Core.Updates;

/// <summary>
/// Phiên bản theo VERSIONING.md mục 2: ba số, so theo từng số (<c>26.12.0901</c> = 26, 12, 901; <c>2.4.1</c> &lt; mọi bản
/// <c>26.M.DDNN</c>). <see cref="Text"/> giữ nguyên chuỗi gốc (số 0 đầu của DDNN) để hiển thị.
/// </summary>
public sealed partial record ReleaseVersion(string Text, Version Value) : IComparable<ReleaseVersion>
{
    [GeneratedRegex(@"^\d{1,4}\.\d{1,4}\.\d{1,4}$", RegexOptions.CultureInvariant)]
    private static partial Regex Shape();

    /// <summary>Chỉ nhận đúng ba số (không <c>v</c>, không hậu tố); null khi sai khuôn.</summary>
    public static ReleaseVersion? TryParse(string? text)
    {
        if (text is null || !Shape().IsMatch(text))
            return null;
        var parts = text.Split('.');
        return new ReleaseVersion(text, new Version(
            int.Parse(parts[0], CultureInfo.InvariantCulture),
            int.Parse(parts[1], CultureInfo.InvariantCulture),
            int.Parse(parts[2], CultureInfo.InvariantCulture)));
    }

    public int CompareTo(ReleaseVersion? other) => other is null ? 1 : Value.CompareTo(other.Value);

    public static bool operator >(ReleaseVersion a, ReleaseVersion b) => a.CompareTo(b) > 0;
    public static bool operator <(ReleaseVersion a, ReleaseVersion b) => a.CompareTo(b) < 0;
    public static bool operator >=(ReleaseVersion a, ReleaseVersion b) => a.CompareTo(b) >= 0;
    public static bool operator <=(ReleaseVersion a, ReleaseVersion b) => a.CompareTo(b) <= 0;

    public override string ToString() => Text;
}

/// <summary>
/// Bản mới nhất của một sản phẩm cho (kênh, nền tảng) của bản đang chạy, đã chọn <c>platforms.&lt;nền tảng&gt;</c> khi có.
/// </summary>
/// <param name="Url">https hoặc null.</param>
/// <param name="Recent">Các bản đã tải được thật, giảm dần, <c>Recent[0] == Latest</c>; null khi bản kê không có (hoặc sai luật).</param>
/// <param name="Paused">Nền tảng tạm dừng phát hành (2.1.1): không khoá, không huy hiệu.</param>
public sealed record ChannelRelease(ReleaseVersion Latest, Uri? Url, IReadOnlyList<ReleaseVersion>? Recent, bool Paused);

/// <summary>Bản kê đã QUA kiểm chữ ký + nội dung (chỉ tạo được qua <see cref="VersionManifestVerifier"/>).</summary>
public sealed class VersionManifest
{
    private readonly Dictionary<string, Dictionary<string, ChannelEntry>> _products;

    internal VersionManifest(long issuedAt, long expiresAt, Dictionary<string, Dictionary<string, ChannelEntry>> products)
    {
        IssuedAt = issuedAt;
        ExpiresAt = expiresAt;
        _products = products;
    }

    public long IssuedAt { get; }
    public long ExpiresAt { get; }

    /// <summary>
    /// Chốt chặn theo kênh (2.1) và theo nền tảng (2.1.1): chỉ đọc đúng (sản phẩm, kênh); có <c>platforms.&lt;nền tảng&gt;</c>
    /// thì dùng nó; <c>url</c>, <c>recent</c> nó không có thì lấy của cấp kênh (2.6). Null khi bản kê không nói gì.
    /// </summary>
    public ChannelRelease? Find(string product, string channel, string platform)
    {
        if (!_products.TryGetValue(product, out var channels) || !channels.TryGetValue(channel, out var entry))
            return null;
        if (entry.Platforms.TryGetValue(platform, out var own))
            return own with { Url = own.Url ?? entry.Release.Url, Recent = own.Recent ?? entry.Release.Recent };
        return entry.Release;
    }

    internal sealed record ChannelEntry(ChannelRelease Release, Dictionary<string, ChannelRelease> Platforms);
}

public enum ManifestCheck
{
    Ok,
    TooLarge,
    SignatureMalformed,
    UnsupportedAlgorithm,
    UnknownKey,
    BadSignature,
    InvalidContent,
    UnsupportedFormat,
    LifetimeTooLong,
    Expired,
    Replayed,
}

/// <summary>
/// <see cref="Manifest"/> chỉ khác null khi <see cref="Status"/> = Ok. <see cref="IssuedAt"/> có khi chữ ký và nội dung
/// đúng (kể cả đã hết hạn) - làm mốc chống phát lại.
/// </summary>
public sealed record ManifestResult(ManifestCheck Status, VersionManifest? Manifest, long? IssuedAt);

/// <summary>
/// Kiểm bản kê ĐÚNG THỨ TỰ: kích thước → chữ ký (trên byte tải về) → chỉ SAU ĐÓ mới phân tích JSON → <c>v</c> → thời hạn
/// (<c>expires_at - issued_at</c> ≤ 7 ngày, chưa hết hạn) → chống phát lại (<c>issued_at</c> không cũ hơn bản đã đệm).
/// </summary>
public static class VersionManifestVerifier
{
    public const int MaxManifestBytes = 256 * 1024;
    public const long MaxLifetimeSeconds = 7 * 24 * 3600;
    public const int MaxRecent = 10;

    private static readonly HashSet<string> KnownPlatforms = new(StringComparer.Ordinal)
        { "windows", "linux", "macos", "android", "ios", "web" };

    public static ManifestResult Verify(ReadOnlySpan<byte> manifest, string? signature, DateTimeOffset now, long? minIssuedAt,
        IReadOnlyDictionary<string, ReadOnlyMemory<byte>> keys)
    {
        if (manifest.Length is 0 or > MaxManifestBytes)
            return Fail(ManifestCheck.TooLarge);

        switch (DetachedJws.Verify(manifest, signature, keys))
        {
            case JwsCheck.Ok: break;
            case JwsCheck.UnsupportedAlgorithm: return Fail(ManifestCheck.UnsupportedAlgorithm);
            case JwsCheck.UnknownKey: return Fail(ManifestCheck.UnknownKey);
            case JwsCheck.BadSignature: return Fail(ManifestCheck.BadSignature);
            default: return Fail(ManifestCheck.SignatureMalformed);
        }

        long issued, expires;
        Dictionary<string, Dictionary<string, VersionManifest.ChannelEntry>> products;
        try
        {
            using var document = JsonDocument.Parse(manifest.ToArray(), new JsonDocumentOptions { MaxDepth = 16 });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return Fail(ManifestCheck.InvalidContent);
            if (!root.TryGetProperty("v", out var v) || v.ValueKind != JsonValueKind.Number || !v.TryGetInt32(out var format))
                return Fail(ManifestCheck.InvalidContent);
            if (format != 1)
                return Fail(ManifestCheck.UnsupportedFormat);
            if (!TryInt64(root, "issued_at", out issued) || !TryInt64(root, "expires_at", out expires) || expires <= issued)
                return Fail(ManifestCheck.InvalidContent);
            if (!root.TryGetProperty("products", out var all) || all.ValueKind != JsonValueKind.Object)
                return Fail(ManifestCheck.InvalidContent);
            products = ReadProducts(all);
        }
        catch (JsonException)
        {
            return Fail(ManifestCheck.InvalidContent);
        }

        if (expires - issued > MaxLifetimeSeconds)
            return Fail(ManifestCheck.LifetimeTooLong);
        if (now.ToUnixTimeSeconds() >= expires)
            return new ManifestResult(ManifestCheck.Expired, null, issued);
        if (minIssuedAt is { } min && issued < min)
            return new ManifestResult(ManifestCheck.Replayed, null, issued);
        return new ManifestResult(ManifestCheck.Ok, new VersionManifest(issued, expires, products), issued);
    }

    private static ManifestResult Fail(ManifestCheck status) => new(status, null, null);

    private static bool TryInt64(JsonElement o, string name, out long value)
    {
        value = 0;
        return o.TryGetProperty(name, out var e) && e.ValueKind == JsonValueKind.Number && e.TryGetInt64(out value) && value > 0;
    }

    /// <summary>
    /// Trường lạ bị bỏ qua (tương thích về sau, 2.6). Mục kênh/nền tảng hỏng (<c>latest</c> sai khuôn) bị BỎ QUA: dữ liệu
    /// không đọc được thì không khoá người dùng. <c>url</c> không phải https ⇒ coi như không có.
    /// </summary>
    private static Dictionary<string, Dictionary<string, VersionManifest.ChannelEntry>> ReadProducts(JsonElement all)
    {
        var result = new Dictionary<string, Dictionary<string, VersionManifest.ChannelEntry>>(StringComparer.Ordinal);
        foreach (var product in all.EnumerateObject())
        {
            if (product.Value.ValueKind != JsonValueKind.Object
                || !product.Value.TryGetProperty("channels", out var channels) || channels.ValueKind != JsonValueKind.Object)
                continue;
            var map = new Dictionary<string, VersionManifest.ChannelEntry>(StringComparer.Ordinal);
            foreach (var channel in channels.EnumerateObject())
            {
                if (ReadRelease(channel.Value) is not { } release)
                    continue;
                var platforms = new Dictionary<string, ChannelRelease>(StringComparer.Ordinal);
                if (channel.Value.TryGetProperty("platforms", out var list) && list.ValueKind == JsonValueKind.Object)
                {
                    foreach (var platform in list.EnumerateObject())
                    {
                        if (KnownPlatforms.Contains(platform.Name) && ReadRelease(platform.Value) is { } own)
                            platforms[platform.Name] = own;
                    }
                }
                map[channel.Name] = new VersionManifest.ChannelEntry(release, platforms);
            }
            result[product.Name] = map;
        }
        return result;
    }

    private static ChannelRelease? ReadRelease(JsonElement e)
    {
        if (e.ValueKind != JsonValueKind.Object
            || !e.TryGetProperty("latest", out var l) || l.ValueKind != JsonValueKind.String
            || ReleaseVersion.TryParse(l.GetString()) is not { } latest)
            return null;
        Uri? url = null;
        if (e.TryGetProperty("url", out var u) && u.ValueKind == JsonValueKind.String
            && Uri.TryCreate(u.GetString(), UriKind.Absolute, out var parsed) && parsed.Scheme == Uri.UriSchemeHttps)
            url = parsed;
        var paused = e.TryGetProperty("paused", out var p) && p.ValueKind == JsonValueKind.True;
        return new ChannelRelease(latest, url, ReadRecent(e, latest), paused);
    }

    /// <summary>
    /// <c>recent</c> (2.6): giảm dần thật sự (không trùng), <c>recent[0] == latest</c>, tối đa <see cref="MaxRecent"/> mục.
    /// Sai một luật ⇒ coi như không có <c>recent</c> (app báo mức vàng, không đoán).
    /// </summary>
    private static IReadOnlyList<ReleaseVersion>? ReadRecent(JsonElement e, ReleaseVersion latest)
    {
        if (!e.TryGetProperty("recent", out var array) || array.ValueKind != JsonValueKind.Array)
            return null;
        var length = array.GetArrayLength();
        if (length is 0 or > MaxRecent)
            return null;
        var list = new List<ReleaseVersion>(length);
        foreach (var item in array.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String || ReleaseVersion.TryParse(item.GetString()) is not { } version
                || (list.Count > 0 && version >= list[^1]))
                return null;
            list.Add(version);
        }
        return list[0].CompareTo(latest) == 0 ? list : null;
    }
}
