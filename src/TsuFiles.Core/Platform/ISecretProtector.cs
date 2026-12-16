// Encrypts the few secrets TsuFiles keeps on disk (the PDF password of a preset) for the signed-in user.

namespace TsuFiles.Core.Platform;

/// <summary>
/// Keeps a secret readable by this user on this computer only. The text it returns names its method and version
/// ("dpapi:v1:..."), so another method can be added later.
/// </summary>
public interface ISecretProtector
{
    /// <summary>The encrypted text to store, or null when it could not be encrypted.</summary>
    string? Protect(string secret);

    /// <summary>The secret, or null when the text is from another user or computer, or damaged.</summary>
    string? Unprotect(string stored);
}
