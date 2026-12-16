// Encrypts secrets with the Windows Data Protection API: only the same Windows user on the same computer reads them back.

using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using TsuFiles.Core.Platform;

namespace TsuFiles.Platform.Windows;

/// <summary><see cref="ISecretProtector"/> on CryptProtectData, scoped to the user. Never shows a Windows prompt.</summary>
[SupportedOSPlatform("windows")]
public sealed partial class DpapiSecretProtector : ISecretProtector
{
    private const string Prefix = "dpapi:v1:";

    private const uint CRYPTPROTECT_UI_FORBIDDEN = 0x1;

    public string? Protect(string secret)
    {
        ArgumentNullException.ThrowIfNull(secret);
        var plain = Encoding.UTF8.GetBytes(secret);
        try
        {
            return Run(plain, protect: true) is { } encrypted ? Prefix + Convert.ToBase64String(encrypted) : null;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
        }
    }

    public string? Unprotect(string stored)
    {
        ArgumentNullException.ThrowIfNull(stored);
        if (!stored.StartsWith(Prefix, StringComparison.Ordinal))
            return null;
        byte[] encrypted;
        try
        {
            encrypted = Convert.FromBase64String(stored[Prefix.Length..]);
        }
        catch (FormatException)
        {
            return null;
        }
        if (encrypted.Length == 0 || Run(encrypted, protect: false) is not { } plain)
            return null;
        try
        {
            return Encoding.UTF8.GetString(plain);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
        }
    }

    private static unsafe byte[]? Run(byte[] input, bool protect)
    {
        fixed (byte* data = input)
        {
            var source = new Blob { Size = input.Length, Data = (nint)data };
            Blob result;
            var ok = protect
                ? CryptProtectData(&source, 0, 0, 0, 0, CRYPTPROTECT_UI_FORBIDDEN, &result)
                : CryptUnprotectData(&source, 0, 0, 0, 0, CRYPTPROTECT_UI_FORBIDDEN, &result);
            if (!ok)
                return null;
            try
            {
                var bytes = new Span<byte>((void*)result.Data, result.Size);
                var copy = bytes.ToArray();
                CryptographicOperations.ZeroMemory(bytes);
                return copy;
            }
            finally
            {
                LocalFree(result.Data);
            }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Blob
    {
        public int Size;
        public nint Data;
    }

    [LibraryImport("crypt32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool CryptProtectData(Blob* input, nint description, nint entropy, nint reserved, nint prompt, uint flags, Blob* output);

    [LibraryImport("crypt32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool CryptUnprotectData(Blob* input, nint description, nint entropy, nint reserved, nint prompt, uint flags, Blob* output);

    [LibraryImport("kernel32.dll")]
    private static partial nint LocalFree(nint memory);
}
