// Ký bản kê phiên bản THỬ bằng khoá Ed25519 sinh trong test (không bao giờ là khoá thật) - dùng chung cho Core và App tests.

using System.Buffers.Text;
using System.Text;
using TsuFiles.Core.Updates;
using Ed25519 = Org.BouncyCastle.Math.EC.Rfc8032.Ed25519;

namespace TsuFiles.Tests.Shared;

internal sealed class TestManifestSigner
{
    public const string Kid = "tsu-versions-test";

    private readonly byte[] _secret = new byte[Ed25519.SecretKeySize];

    public TestManifestSigner(byte seed = 7)
    {
        for (var i = 0; i < _secret.Length; i++)
            _secret[i] = (byte)(seed + i);
        var publicKey = new byte[Ed25519.PublicKeySize];
        Ed25519.GeneratePublicKey(_secret, 0, publicKey, 0);
        Keys = new Dictionary<string, ReadOnlyMemory<byte>>(StringComparer.Ordinal) { [Kid] = publicKey };
    }

    public IReadOnlyDictionary<string, ReadOnlyMemory<byte>> Keys { get; }

    public string Sign(byte[] payload, string kid = Kid, string alg = "EdDSA")
    {
        var header = Base64Url.EncodeToString(Encoding.UTF8.GetBytes($$"""{"alg":"{{alg}}","kid":"{{kid}}"}"""));
        var input = Encoding.ASCII.GetBytes(header + "." + Base64Url.EncodeToString(payload));
        var signature = new byte[Ed25519.SignatureSize];
        Ed25519.Sign(_secret, 0, input, 0, input.Length, signature, 0);
        return header + ".." + Base64Url.EncodeToString(signature);
    }

    public VersionDocument Document(string json)
    {
        var bytes = Encoding.UTF8.GetBytes(json);
        return new VersionDocument(bytes, Sign(bytes));
    }

    /// <summary>Bản kê một sản phẩm tsufiles; <paramref name="channel"/> là JSON của mục kênh.</summary>
    public static string Manifest(DateTimeOffset issued, string channelName, string channel, int lifetimeDays = 7) =>
        "{\"v\":1,\"issued_at\":" + issued.ToUnixTimeSeconds() + ",\"expires_at\":" + issued.AddDays(lifetimeDays).ToUnixTimeSeconds()
        + ",\"products\":{\"tsufiles\":{\"channels\":{\"" + channelName + "\":" + channel + "}}}}";
}

internal sealed class FixedSource(Func<VersionDocument> next) : IVersionSource
{
    public int Calls { get; private set; }

    public Task<VersionDocument> FetchAsync(CancellationToken cancellationToken)
    {
        Calls++;
        return Task.FromResult(next());
    }
}
