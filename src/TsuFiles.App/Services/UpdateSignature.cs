// Signatures over a release's SHA256SUMS files. The checksum file only shows that a download arrived intact: it sits on
// the same release as the installer, so whoever could replace one could replace the other. Each checksum file is
// therefore signed with TsuFiles's update key (ECDSA P-256 over SHA-256) on the maintainer's PC
// (build/sign-checksums.ps1, run by build/sign-release.ps1), and the signature is attached to the release next to it
// as <name>.sig. Official builds carry the public half (TsuFilesUpdatePublicKey in Directory.Build.props), so the updater
// can tell a checksum file TsuFiles wrote from any other, on every platform.
// TsuFiles (UQ3): the build may carry a key ring, "|" between keys (the main key first, then a backup kept offline), so a
// lost or leaked main key can be retired by a release signed with the backup one, without stranding installed copies.

using System.Security.Cryptography;

namespace TsuFiles.App.Services;

internal static class UpdateSignature
{
    /// <summary>The signature of "Filee-2.4.0-SHA256SUMS.txt" is "Filee-2.4.0-SHA256SUMS.txt.sig".</summary>
    public const string Extension = ".sig";

    /// <summary>Most keys a build may carry; more is a configuration error and nothing verifies.</summary>
    public const int MaxKeys = 4;

    /// <summary>The keys of a "|"-separated key ring, blanks left out.</summary>
    public static string[] Keys(string? keyRing) =>
        (keyRing ?? "").Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    /// <summary>
    /// True when <paramref name="signature"/> (base64 of the 64-byte r‖s form) is a signature of
    /// <paramref name="data"/> by one of the keys of <paramref name="keyRing"/> (base64 SubjectPublicKeyInfo of P-256
    /// keys, "|" between them, at most <see cref="MaxKeys"/>). A key or signature that can't be read counts as a wrong
    /// one; so does a key with bytes after its SubjectPublicKeyInfo.
    /// </summary>
    public static bool Verify(byte[] data, string signature, string keyRing)
    {
        var keys = Keys(keyRing);
        if (keys.Length is 0 or > MaxKeys)
            return false;
        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String(signature.Trim());
        }
        catch (FormatException)
        {
            return false;
        }
        return bytes.Length == 64 && keys.Any(key => VerifyOne(data, bytes, key));
    }

    private static bool VerifyOne(byte[] data, byte[] signature, string publicKey)
    {
        try
        {
            var spki = Convert.FromBase64String(publicKey);
            using var key = ECDsa.Create();
            key.ImportSubjectPublicKeyInfo(spki, out var read);
            if (read != spki.Length || key.ExportParameters(false).Curve.Oid.Value != ECCurve.NamedCurves.nistP256.Oid.Value)
                return false;
            return key.VerifyData(data, signature, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException)
        {
            return false;
        }
    }
}

/// <summary>
/// The update was downloaded but is not TsuFiles's: the checksum file is not signed with the update key, or the installer
/// is not signed by TsuFiles's publisher. The app says so instead of "couldn't download".
/// </summary>
internal sealed class UpdateVerificationException(string message) : IOException(message);
