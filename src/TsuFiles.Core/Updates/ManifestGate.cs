// TsuFiles (Phase REL1 R2, APP_INTEGRITY.md 2.2, 2.6): cổng phiên bản theo bản kê chung có chữ ký. Thay cơ chế riêng cũ
// files.tsumind.com/phien-ban.json (đường đó vẫn phục vụ bản 2.4.x đã cài, mục 2.5).

using System.Globalization;
using System.Net;
using System.Text;

namespace TsuFiles.Core.Updates;

/// <summary>Byte bản kê + chuỗi chữ ký tách, CHƯA kiểm.</summary>
public sealed record VersionDocument(byte[] Manifest, string Signature);

/// <summary>Nguồn bản kê. Lỗi mạng (<see cref="HttpRequestException"/>, hết giờ, <see cref="IOException"/>) ném ra ngoài.</summary>
public interface IVersionSource
{
    Task<VersionDocument> FetchAsync(CancellationToken cancellationToken);
}

/// <summary>
/// GET bản kê từ địa chỉ cố định (<see cref="ManifestKeys"/>), chỉ nhận 200 (bên gọi tạo HttpClient KHÔNG theo chuyển hướng),
/// giới hạn số byte. Đường mạng E1 (ADR-0008): ngoài User-Agent chỉ gửi <c>X-Tsu-App</c> (sản phẩm/phiên bản/kênh/nền tảng,
/// I5) - không cookie, mã cài đặt, ngôn ngữ hay định danh.
/// </summary>
public sealed class HttpVersionSource(HttpClient http, string? appHeader = null) : IVersionSource
{
    public const string AppHeader = "X-Tsu-App";

    public async Task<VersionDocument> FetchAsync(CancellationToken cancellationToken)
    {
        var manifest = await GetAsync(new Uri(ManifestKeys.ManifestUrl), VersionManifestVerifier.MaxManifestBytes, cancellationToken)
            .ConfigureAwait(false);
        var signature = await GetAsync(new Uri(ManifestKeys.SignatureUrl), DetachedJws.MaxLength, cancellationToken).ConfigureAwait(false);
        return new VersionDocument(manifest, Encoding.ASCII.GetString(signature));
    }

    /// <summary><c>tsufiles/&lt;phiên bản&gt;/&lt;kênh&gt;/&lt;nền tảng&gt;</c>; null khi một phần sai khuôn (khi đó không gửi).</summary>
    public static string? HeaderValue(string version, string channel, string platform) =>
        ReleaseVersion.TryParse(version) is not null && IsToken(channel) && IsToken(platform)
            ? $"{ManifestKeys.Product}/{version}/{channel}/{platform}"
            : null;

    private static bool IsToken(string s) => s.Length is > 0 and <= 16 && s.All(c => c is >= 'a' and <= 'z');

    private async Task<byte[]> GetAsync(Uri uri, int max, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        if (appHeader is not null)
            request.Headers.TryAddWithoutValidation(AppHeader, appHeader);
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode != HttpStatusCode.OK)
            throw new HttpRequestException("Bản kê trả mã " + ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture), null,
                response.StatusCode);
        if (response.Content.Headers.ContentLength is { } length && length > max)
            throw new HttpRequestException("Bản kê quá lớn");
        var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await using (stream.ConfigureAwait(false))
        {
            var buffer = new byte[max + 1];
            var total = 0;
            int n;
            while (total <= max && (n = await stream.ReadAsync(buffer.AsMemory(total, buffer.Length - total), cancellationToken)
                       .ConfigureAwait(false)) > 0)
                total += n;
            if (total > max)
                throw new HttpRequestException("Bản kê quá lớn");
            return buffer.AsSpan(0, total).ToArray();
        }
    }
}

/// <summary>
/// Đệm bản kê ĐÃ QUA kiểm. Đọc lại luôn kiểm lại đầy đủ (tệp đệm bị sửa tay ⇒ chữ ký sai ⇒ bỏ). Mọi lỗi đọc ⇒ coi như
/// không có đệm.
/// </summary>
public sealed class VersionManifestCache(string directory)
{
    public const string ManifestFile = "versions.json";
    public const string SignatureFile = "versions.json.sig";

    public string Directory { get; } = directory;

    public VersionDocument? Load()
    {
        try
        {
            var manifest = Path.Combine(Directory, ManifestFile);
            var signature = Path.Combine(Directory, SignatureFile);
            if (!File.Exists(manifest) || !File.Exists(signature))
                return null;
            if (new FileInfo(manifest).Length > VersionManifestVerifier.MaxManifestBytes
                || new FileInfo(signature).Length > DetachedJws.MaxLength)
                return null;
            return new VersionDocument(File.ReadAllBytes(manifest), File.ReadAllText(signature, Encoding.ASCII));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Ghi nguyên tử từng tệp. Hỏng giữa chừng (lệch cặp) ⇒ lần đọc sau chữ ký sai ⇒ bỏ - an toàn.</summary>
    public void Save(VersionDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        System.IO.Directory.CreateDirectory(Directory);
        WriteAtomic(ManifestFile, document.Manifest);
        WriteAtomic(SignatureFile, Encoding.ASCII.GetBytes(document.Signature));
    }

    private void WriteAtomic(string name, byte[] data)
    {
        var target = Path.Combine(Directory, name);
        var temporary = target + ".tmp";
        File.WriteAllBytes(temporary, data);
        File.Move(temporary, target, overwrite: true);
    }
}

public enum GateStatus
{
    /// <summary>Đang chạy bản mới nhất của kênh + nền tảng (hoặc bản kê không có mục cho bản này, hoặc nền tảng tạm dừng).</summary>
    Ok,

    /// <summary>Có bản mới hơn trên kênh + nền tảng của mình ⇒ KHOÁ (I2).</summary>
    UpdateRequired,

    /// <summary>Không có bản kê hợp lệ (lỗi mạng + không có đệm còn hạn) ⇒ KHÔNG chặn, không huy hiệu (2.2, 2.6).</summary>
    Unknown,

    /// <summary>Phiên bản đang chạy sai khuôn (bản tự dựng) ⇒ cổng không áp dụng.</summary>
    NotApplicable,
}

/// <summary>Mức huy hiệu "bản cũ" (APP_INTEGRITY 2.6).</summary>
public enum BadgeLevel
{
    None,

    /// <summary><c>k</c> = 1: chấm than vàng.</summary>
    Warning,

    /// <summary><c>k</c> ≥ 2: chấm than đỏ.</summary>
    Critical,
}

/// <param name="Latest">Bản mới nhất của kênh + nền tảng (chỉ khi khoá).</param>
/// <param name="Behind"><c>k</c> của mục 2.6: số bản trong <c>recent</c> mới hơn bản đang chạy; thiếu <c>recent</c> mà vẫn cũ ⇒ 1.</param>
/// <param name="Problem">Lý do bản kê tải về bị bỏ (null khi tải về đúng hoặc lỗi mạng).</param>
/// <param name="FromCache">Quyết định dựa trên bản kê đã đệm.</param>
public sealed record GateDecision(GateStatus Status, ReleaseVersion? Current, ReleaseVersion? Latest, Uri? Url, int Behind,
    ManifestCheck? Problem, bool FromCache)
{
    public bool IsLocked => Status == GateStatus.UpdateRequired;

    public BadgeLevel Badge => !IsLocked ? BadgeLevel.None : Behind >= 2 ? BadgeLevel.Critical : BadgeLevel.Warning;
}

/// <summary>
/// Cổng phiên bản: lỗi mạng hay bản kê hỏng KHÔNG BAO GIỜ khoá người dùng; chỉ bản kê đã qua kiểm chữ ký mới khoá. Không có
/// công tắc tắt (APP_INTEGRITY 2.2: mọi app MUST kiểm) - cài đặt "Kiểm tra cập nhật" chỉ điều khiển thẻ nhắc của GitHub.
/// </summary>
public sealed class ManifestGate
{
    public static readonly TimeSpan FetchTimeout = TimeSpan.FromSeconds(5);

    private readonly IVersionSource _source;
    private readonly VersionManifestCache _cache;
    private readonly Func<DateTimeOffset> _clock;
    private readonly IReadOnlyDictionary<string, ReadOnlyMemory<byte>> _keys;

    /// <param name="keys">Chỉ test truyền khoá thử; ứng dụng luôn dùng <see cref="ManifestKeys.Production"/>.</param>
    public ManifestGate(IVersionSource source, VersionManifestCache cache, Func<DateTimeOffset> clock,
        IReadOnlyDictionary<string, ReadOnlyMemory<byte>>? keys = null)
    {
        _source = source;
        _cache = cache;
        _clock = clock;
        _keys = keys ?? ManifestKeys.Production;
    }

    public async Task<GateDecision> CheckAsync(string channel, string platform, string currentVersion, CancellationToken cancellationToken)
    {
        if (ReleaseVersion.TryParse(currentVersion) is not { } current)
            return new GateDecision(GateStatus.NotApplicable, null, null, null, 0, null, false);

        var now = _clock();
        var cached = _cache.Load() is { } document
            ? VersionManifestVerifier.Verify(document.Manifest, document.Signature, now, null, _keys)
            : null;

        VersionDocument? fetched = null;
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(FetchTimeout);
            fetched = await _source.FetchAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // hết 5 giây
        }
        catch (HttpRequestException)
        {
        }
        catch (IOException)
        {
        }

        ManifestCheck? problem = null;
        if (fetched is not null)
        {
            var fresh = VersionManifestVerifier.Verify(fetched.Manifest, fetched.Signature, now, cached?.IssuedAt, _keys);
            if (fresh.Manifest is { } manifest)
            {
                TrySave(fetched);
                return Decide(manifest, channel, platform, current, null, false);
            }
            problem = fresh.Status;
        }

        return cached?.Manifest is { } old
            ? Decide(old, channel, platform, current, problem, true)
            : new GateDecision(GateStatus.Unknown, current, null, null, 0, problem, false);
    }

    /// <summary>Chốt chặn theo kênh + nền tảng; nền tảng <c>paused</c> không bị khoá (2.1.1).</summary>
    public static GateDecision Decide(VersionManifest manifest, string channel, string platform, ReleaseVersion current,
        ManifestCheck? problem = null, bool fromCache = false)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(current);
        if (manifest.Find(ManifestKeys.Product, channel, platform) is { Paused: false } release && release.Latest > current)
        {
            var behind = release.Recent is { } recent ? Math.Max(1, recent.Count(v => v > current)) : 1;
            return new GateDecision(GateStatus.UpdateRequired, current, release.Latest, release.Url, behind, problem, fromCache);
        }
        return new GateDecision(GateStatus.Ok, current, null, null, 0, problem, fromCache);
    }

    private void TrySave(VersionDocument document)
    {
        try
        {
            _cache.Save(document);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }
}
