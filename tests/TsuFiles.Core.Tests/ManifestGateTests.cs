// Phase REL1 R2 - cổng phiên bản theo bản kê chung (APP_INTEGRITY.md 2.1, 2.1.1, 2.2, 2.6, mục 6).

using System.Net;
using System.Text;
using TsuFiles.Core.Updates;
using TsuFiles.Tests.Shared;

namespace TsuFiles.Core.Tests;

public sealed class ManifestGateTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 10, 0, 0, TimeSpan.Zero);
    private readonly TestManifestSigner _signer = new();
    private readonly string _dir = Directory.CreateTempSubdirectory("tsufiles-gate-").FullName;

    public void Dispose() => Directory.Delete(_dir, true);

    private ManifestGate Gate(IVersionSource source) =>
        new(source, new VersionManifestCache(_dir), () => Now, _signer.Keys);

    private static string Github(string latest, string? recent = null, string? platforms = null) =>
        "{\"latest\":\"" + latest + "\",\"url\":\"https://github.com/tsumind-org/tsufiles/releases/latest\""
        + (recent is null ? "" : ",\"recent\":" + recent) + (platforms is null ? "" : ",\"platforms\":" + platforms) + "}";

    private Task<GateDecision> Check(string manifestJson, string current = "26.12.0901", string channel = "github",
        string platform = "windows", string manifestChannel = "github") =>
        Gate(new FixedSource(() => _signer.Document(TestManifestSigner.Manifest(Now.AddHours(-1), manifestChannel, manifestJson))))
            .CheckAsync(channel, platform, current, TestContext.Current.CancellationToken);

    [Fact]
    public async Task A_newer_release_on_the_own_channel_locks_with_the_latest_version()
    {
        var decision = await Check(Github("26.12.1501"));
        Assert.Equal(GateStatus.UpdateRequired, decision.Status);
        Assert.Equal("26.12.1501", decision.Latest!.Text);
        Assert.Equal(new Uri("https://github.com/tsumind-org/tsufiles/releases/latest"), decision.Url);
        Assert.False(decision.FromCache);
    }

    [Theory]
    [InlineData("26.12.0901")]
    [InlineData("26.12.0802")]
    public async Task The_same_or_an_older_latest_does_not_lock(string latest)
    {
        var decision = await Check(Github(latest));
        Assert.Equal(GateStatus.Ok, decision.Status);
        Assert.Equal(BadgeLevel.None, decision.Badge);
    }

    [Fact]
    public async Task The_2_4_x_versions_are_older_than_every_26_M_DDNN()
    {
        Assert.True(ReleaseVersion.TryParse("26.1.0101")! > ReleaseVersion.TryParse("2.4.1")!);
        Assert.True(ReleaseVersion.TryParse("26.12.1001")! > ReleaseVersion.TryParse("26.12.0901")!);
        Assert.True(ReleaseVersion.TryParse("26.12.0902")! > ReleaseVersion.TryParse("26.12.0901")!);
        Assert.Equal(GateStatus.UpdateRequired, (await Check(Github("26.12.0901"), current: "2.4.1")).Status);
    }

    [Fact]
    public async Task A_newer_release_on_another_channel_does_not_lock()
    {
        var decision = await Check(Github("27.1.0101"), manifestChannel: "scoop");
        Assert.Equal(GateStatus.Ok, decision.Status);
    }

    [Fact]
    public async Task The_platform_entry_wins_and_a_paused_platform_is_never_locked()
    {
        var platforms = """{"windows":{"latest":"26.12.0901"},"linux":{"latest":"26.12.1501","paused":true}}""";
        // Cấp kênh nói 26.12.1501 nhưng windows chưa có bản đó: không khoá bản Windows.
        Assert.Equal(GateStatus.Ok, (await Check(Github("26.12.1501", platforms: platforms))).Status);
        Assert.Equal(GateStatus.Ok, (await Check(Github("26.12.1501", platforms: platforms), current: "2.4.1", platform: "linux")).Status);
        // macOS không có mục riêng ⇒ dùng latest cấp kênh.
        Assert.Equal(GateStatus.UpdateRequired, (await Check(Github("26.12.1501", platforms: platforms), platform: "macos")).Status);
    }

    [Fact]
    public async Task A_platform_without_its_own_url_uses_the_channel_url()
    {
        var decision = await Check(Github("26.12.0901", platforms: """{"windows":{"latest":"26.12.1501"}}"""));
        Assert.Equal(GateStatus.UpdateRequired, decision.Status);
        Assert.Equal("26.12.1501", decision.Latest!.Text);
        Assert.NotNull(decision.Url);
    }

    // Huy hiệu (2.6): k = 0 không, k = 1 vàng, k >= 2 đỏ, thiếu recent ⇒ vàng.
    [Theory]
    [InlineData("26.12.0901", "[\"26.12.0901\",\"26.11.2501\"]", BadgeLevel.None, 0)]
    [InlineData("26.12.1501", "[\"26.12.1501\",\"26.12.0901\"]", BadgeLevel.Warning, 1)]
    [InlineData("26.12.2001", "[\"26.12.2001\",\"26.12.1501\",\"26.12.0901\"]", BadgeLevel.Critical, 2)]
    [InlineData("26.12.1501", null, BadgeLevel.Warning, 1)]
    public async Task The_badge_level_counts_the_newer_releases_in_recent(string latest, string? recent, BadgeLevel badge, int behind)
    {
        var decision = await Check(Github(latest, recent));
        Assert.Equal(badge, decision.Badge);
        Assert.Equal(behind, decision.Behind);
    }

    [Fact]
    public async Task A_platform_entry_without_recent_counts_with_the_channel_recent()
    {
        var decision = await Check(Github("26.12.2001", "[\"26.12.2001\",\"26.12.1501\",\"26.12.0901\"]",
            """{"windows":{"latest":"26.12.2001"}}"""));
        Assert.Equal(BadgeLevel.Critical, decision.Badge);
        Assert.Equal(2, decision.Behind);
    }

    [Fact]
    public async Task Raising_windows_does_not_lock_macos_when_macos_has_its_own_entry()
    {
        var platforms = """{"windows":{"latest":"26.12.1501"},"macos":{"latest":"2.4.1"}}""";
        Assert.Equal(GateStatus.UpdateRequired, (await Check(Github("2.4.1", platforms: platforms), current: "26.12.0901")).Status);
        Assert.Equal(GateStatus.Ok, (await Check(Github("2.4.1", platforms: platforms), current: "2.4.1", platform: "macos")).Status);
    }

    [Theory]
    [InlineData("[\"26.12.0901\",\"26.12.1501\"]")]            // không giảm dần
    [InlineData("[\"26.12.2001\",\"26.12.2001\"]")]            // trùng
    [InlineData("[\"26.12.1001\",\"26.11.0101\",\"26.10.0101\"]")] // recent[0] != latest
    [InlineData("[\"x\"]")]
    [InlineData("[]")]
    public async Task A_recent_list_that_breaks_a_rule_counts_as_missing(string recent)
    {
        var decision = await Check(Github("26.12.2001", recent));
        Assert.Equal(GateStatus.UpdateRequired, decision.Status);
        Assert.Equal(BadgeLevel.Warning, decision.Badge);
    }

    [Fact]
    public async Task A_bad_signature_never_locks()
    {
        var other = new TestManifestSigner(seed: 99);
        var bytes = Encoding.UTF8.GetBytes(TestManifestSigner.Manifest(Now, "github", Github("27.1.0101")));
        var decision = await Gate(new FixedSource(() => new VersionDocument(bytes, other.Sign(bytes))))
            .CheckAsync("github", "windows", "26.12.0901", TestContext.Current.CancellationToken);
        Assert.Equal(GateStatus.Unknown, decision.Status);
        Assert.Equal(ManifestCheck.BadSignature, decision.Problem);
    }

    [Fact]
    public void Tampered_bytes_an_unknown_key_another_algorithm_and_extra_header_fields_are_rejected()
    {
        var bytes = Encoding.UTF8.GetBytes(TestManifestSigner.Manifest(Now, "github", Github("27.1.0101")));
        var signature = _signer.Sign(bytes);
        var tampered = (byte[])bytes.Clone();
        tampered[^3] ^= 1;
        Assert.Equal(ManifestCheck.BadSignature, VersionManifestVerifier.Verify(tampered, signature, Now, null, _signer.Keys).Status);
        Assert.Equal(ManifestCheck.UnknownKey,
            VersionManifestVerifier.Verify(bytes, _signer.Sign(bytes, kid: "khac"), Now, null, _signer.Keys).Status);
        Assert.Equal(ManifestCheck.UnsupportedAlgorithm,
            VersionManifestVerifier.Verify(bytes, _signer.Sign(bytes, alg: "none"), Now, null, _signer.Keys).Status);
        Assert.Equal(ManifestCheck.SignatureMalformed, VersionManifestVerifier.Verify(bytes, "", Now, null, _signer.Keys).Status);
        Assert.Equal(ManifestCheck.SignatureMalformed,
            VersionManifestVerifier.Verify(bytes, signature.Replace("..", ".eA.", StringComparison.Ordinal), Now, null, _signer.Keys).Status);
        Assert.Equal(ManifestCheck.Ok, VersionManifestVerifier.Verify(bytes, signature + "\n", Now, null, _signer.Keys).Status);
    }

    [Fact]
    public void Expired_too_long_lived_replayed_and_unknown_formats_are_rejected()
    {
        VersionDocument Doc(string json) => _signer.Document(json);
        var expired = Doc(TestManifestSigner.Manifest(Now.AddDays(-8), "github", Github("27.1.0101")));
        Assert.Equal(ManifestCheck.Expired, VersionManifestVerifier.Verify(expired.Manifest, expired.Signature, Now, null, _signer.Keys).Status);
        var longLived = Doc(TestManifestSigner.Manifest(Now, "github", Github("27.1.0101"), lifetimeDays: 8));
        Assert.Equal(ManifestCheck.LifetimeTooLong,
            VersionManifestVerifier.Verify(longLived.Manifest, longLived.Signature, Now, null, _signer.Keys).Status);
        var fresh = Doc(TestManifestSigner.Manifest(Now.AddHours(-2), "github", Github("27.1.0101")));
        Assert.Equal(ManifestCheck.Replayed, VersionManifestVerifier.Verify(fresh.Manifest, fresh.Signature, Now,
            Now.AddHours(-1).ToUnixTimeSeconds(), _signer.Keys).Status);
        var v2 = Doc("{\"v\":2,\"issued_at\":1,\"expires_at\":2,\"products\":{}}");
        Assert.Equal(ManifestCheck.UnsupportedFormat, VersionManifestVerifier.Verify(v2.Manifest, v2.Signature, Now, null, _signer.Keys).Status);
        var junk = Doc("[1,2]");
        Assert.Equal(ManifestCheck.InvalidContent, VersionManifestVerifier.Verify(junk.Manifest, junk.Signature, Now, null, _signer.Keys).Status);
    }

    [Fact]
    public async Task Offline_with_a_valid_cache_uses_the_cache_and_offline_without_one_does_not_lock()
    {
        var gate = Gate(new FixedSource(() => throw new HttpRequestException("ngoại tuyến")));
        var none = await gate.CheckAsync("github", "windows", "26.12.0901", TestContext.Current.CancellationToken);
        Assert.Equal(GateStatus.Unknown, none.Status);
        Assert.Equal(BadgeLevel.None, none.Badge);

        new VersionManifestCache(_dir).Save(_signer.Document(TestManifestSigner.Manifest(Now.AddDays(-1), "github", Github("26.12.1501"))));
        var cached = await gate.CheckAsync("github", "windows", "26.12.0901", TestContext.Current.CancellationToken);
        Assert.Equal(GateStatus.UpdateRequired, cached.Status);
        Assert.True(cached.FromCache);
    }

    [Fact]
    public async Task An_expired_cache_does_not_lock_offline()
    {
        new VersionManifestCache(_dir).Save(_signer.Document(TestManifestSigner.Manifest(Now.AddDays(-10), "github", Github("26.12.1501"))));
        var decision = await Gate(new FixedSource(() => throw new HttpRequestException("ngoại tuyến")))
            .CheckAsync("github", "windows", "26.12.0901", TestContext.Current.CancellationToken);
        Assert.Equal(GateStatus.Unknown, decision.Status);
    }

    [Fact]
    public async Task A_cache_edited_by_hand_is_ignored()
    {
        var cache = new VersionManifestCache(_dir);
        cache.Save(_signer.Document(TestManifestSigner.Manifest(Now.AddDays(-1), "github", Github("26.12.1501"))));
        var path = Path.Combine(_dir, VersionManifestCache.ManifestFile);
        await File.WriteAllTextAsync(path, (await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken))
            .Replace("26.12.1501", "26.12.1502", StringComparison.Ordinal), TestContext.Current.CancellationToken);
        var decision = await Gate(new FixedSource(() => throw new HttpRequestException("ngoại tuyến")))
            .CheckAsync("github", "windows", "26.12.0901", TestContext.Current.CancellationToken);
        Assert.Equal(GateStatus.Unknown, decision.Status);
    }

    [Fact]
    public async Task An_older_manifest_than_the_cache_is_a_replay_and_the_cache_decides()
    {
        new VersionManifestCache(_dir).Save(_signer.Document(TestManifestSigner.Manifest(Now.AddHours(-1), "github", Github("26.12.1501"))));
        var replay = _signer.Document(TestManifestSigner.Manifest(Now.AddDays(-2), "github", Github("26.12.0901")));
        var decision = await Gate(new FixedSource(() => replay))
            .CheckAsync("github", "windows", "26.12.0901", TestContext.Current.CancellationToken);
        Assert.Equal(ManifestCheck.Replayed, decision.Problem);
        Assert.Equal(GateStatus.UpdateRequired, decision.Status);
        Assert.True(decision.FromCache);
    }

    [Fact]
    public async Task A_self_built_version_is_not_gated()
    {
        var decision = await Check(Github("27.1.0101"), current: "0.0.0-dev");
        Assert.Equal(GateStatus.NotApplicable, decision.Status);
    }

    [Fact]
    public async Task A_non_https_url_is_dropped()
    {
        var decision = await Check("{\"latest\":\"27.1.0101\",\"url\":\"http://example.com/x\"}");
        Assert.Equal(GateStatus.UpdateRequired, decision.Status);
        Assert.Null(decision.Url);
    }

    [Fact]
    public async Task The_http_source_sends_only_the_app_header_and_refuses_redirects_and_oversize()
    {
        var handler = new Recorder(HttpStatusCode.OK, new byte[10]);
        var source = new HttpVersionSource(new HttpClient(handler), HttpVersionSource.HeaderValue("26.12.0901", "github", "windows"));
        await source.FetchAsync(TestContext.Current.CancellationToken);
        Assert.All(handler.Requests, r =>
        {
            Assert.Equal("tsufiles/26.12.0901/github/windows", r.Headers.GetValues(HttpVersionSource.AppHeader).Single());
            Assert.Null(r.Headers.Authorization);
            Assert.False(r.Headers.Contains("Cookie"));
        });
        Assert.Equal([ManifestKeys.ManifestUrl, ManifestKeys.SignatureUrl], handler.Requests.Select(r => r.RequestUri!.ToString()));

        await Assert.ThrowsAsync<HttpRequestException>(() =>
            new HttpVersionSource(new HttpClient(new Recorder(HttpStatusCode.Found, []))).FetchAsync(TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<HttpRequestException>(() =>
            new HttpVersionSource(new HttpClient(new Recorder(HttpStatusCode.OK, new byte[VersionManifestVerifier.MaxManifestBytes + 1])))
                .FetchAsync(TestContext.Current.CancellationToken));
        Assert.Null(HttpVersionSource.HeaderValue("bản lạ", "github", "windows"));
        Assert.Null(HttpVersionSource.HeaderValue("26.12.0901", "Git Hub", "windows"));
    }

    [Fact]
    public void The_lock_texts_are_the_standard_s_words_exactly()
    {
        Assert.Equal("Cần cập nhật ứng dụng", UpdateRequiredText.Title);
        Assert.Equal("Cập nhật ngay", UpdateRequiredText.Primary);
        Assert.Equal("Xuất dữ liệu", UpdateRequiredText.Secondary);
        Assert.Equal("Đã có phiên bản 26.12.1501. Để bảo vệ an toàn cho bạn và hệ thống, phiên bản 26.12.0901 không còn được sử dụng. "
                     + "Vui lòng cập nhật lên phiên bản mới nhất.",
            UpdateRequiredText.Body(ReleaseVersion.TryParse("26.12.1501"), ReleaseVersion.TryParse("26.12.0901")));
        Assert.Equal("Có phiên bản mới - cần cập nhật", UpdateRequiredText.BadgeLabel(BadgeLevel.Warning));
        Assert.Equal("Đã cũ nhiều phiên bản - cần cập nhật ngay", UpdateRequiredText.BadgeLabel(BadgeLevel.Critical));
        Assert.Null(UpdateRequiredText.BadgeLabel(BadgeLevel.None));
    }

    [Fact]
    public void The_pinned_keys_are_32_byte_ed25519_keys_with_their_kids()
    {
        Assert.Equal(["tsu-versions-2026", "tsu-versions-2026b"], ManifestKeys.Production.Keys.Order());
        Assert.All(ManifestKeys.Production.Values, k => Assert.Equal(32, k.Length));
        Assert.StartsWith("https://tsumind.com/.well-known/", ManifestKeys.ManifestUrl, StringComparison.Ordinal);
    }

    [Fact]
    public void The_schedule_rechecks_after_30_minutes_in_the_background_and_holds_the_modal_while_busy()
    {
        var now = Now;
        var schedule = new GateSchedule(() => now);
        schedule.Deactivated();
        now += TimeSpan.FromMinutes(29);
        Assert.False(schedule.Activated());
        schedule.Deactivated();
        now += TimeSpan.FromMinutes(30);
        Assert.True(schedule.Activated());

        Assert.True(schedule.TryBeginCheck());
        Assert.False(schedule.TryBeginCheck());
        var locked = new GateDecision(GateStatus.UpdateRequired, null, ReleaseVersion.TryParse("27.1.0101"), null, 1, null, false);
        Assert.Null(schedule.EndCheck(locked, busy: true));
        Assert.True(schedule.IsLocked);
        Assert.False(schedule.TryBeginCheck());
        Assert.Same(locked, schedule.Idle());
        Assert.Null(schedule.Idle());
    }

    private sealed class Recorder(HttpStatusCode status, byte[] body) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(new HttpResponseMessage(status) { Content = new ByteArrayContent(body) });
        }
    }
}
