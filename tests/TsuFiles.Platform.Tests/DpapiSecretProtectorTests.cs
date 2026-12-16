using TsuFiles.Platform.Windows;

namespace TsuFiles.Platform.Tests;

/// <summary>The PDF password of a preset, encrypted for the Windows user.</summary>
public sealed class DpapiSecretProtectorTests
{
    [Fact]
    public void A_secret_comes_back_and_a_damaged_or_foreign_text_does_not()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("The Data Protection API is part of Windows.");
            return;
        }
        var protector = new DpapiSecretProtector();

        var stored = protector.Protect("mật khẩu thử 1234")!;

        Assert.StartsWith("dpapi:v1:", stored);
        Assert.DoesNotContain("1234", stored);
        Assert.Equal("mật khẩu thử 1234", protector.Unprotect(stored));
        Assert.NotEqual(stored, protector.Protect("mật khẩu thử 1234"));

        var bytes = Convert.FromBase64String(stored["dpapi:v1:".Length..]);
        bytes[^1] ^= 1;
        Assert.Null(protector.Unprotect("dpapi:v1:" + Convert.ToBase64String(bytes)));
        Assert.Null(protector.Unprotect("dpapi:v1:"));
        Assert.Null(protector.Unprotect("dpapi:v1:***"));
        Assert.Null(protector.Unprotect("mật khẩu thử 1234"));
    }
}
