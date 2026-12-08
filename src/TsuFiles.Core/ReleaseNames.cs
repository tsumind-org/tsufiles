// TsuFiles: tên tệp của một bản phát hành Windows (Phase REL1 R0, bộ quy ước VERSIONING.md 2.2 + 2.4, phiếu 20261117-V1).
// Từ bản 26.M.DDNN, Release mang HAI bộ tên cho cùng nội dung:
//  - khuôn mới {tên-gói}_{phiên bản}_{os}-{arch}-{loại}.{ext} + tệp gộp SHA256SUMS.txt (trình cập nhật từ bản này, trang tải về,
//    Scoop, winget);
//  - bộ tên cũ tsudev-files-<ver>-win-Setup.exe / -win-Portable.zip / -SHA256SUMS.txt (+ .sig): trình cập nhật của 2.4.0-vn.1 và
//    2.4.1-vn.1 đã cài chỉ tìm các hậu tố này (tests LegacyUpdaterCompatTests). GIỮ cho tới khi bỏ hỗ trợ cập nhật từ 2.4.x.
// build/build-installer.ps1, .github/workflows/release.yml, packaging/package.json và website dùng cùng khuôn này.

namespace TsuFiles.Core;

/// <summary>Tên tệp phát hành Windows x64 (ADR-0010: chỉ một target).</summary>
public static class ReleaseNames
{
    /// <summary>Tên gói trong khuôn mới.</summary>
    public const string Package = "tsufiles";

    /// <summary>Tệp gộp mã SHA-256 của mọi tệp tải về, ký kèm <c>SHA256SUMS.txt.sig</c>.</summary>
    public const string Checksums = "SHA256SUMS.txt";

    private const string SetupSuffix = "_windows-x64-setup.exe";

    /// <summary>"tsufiles_26.12.0901_windows-x64-setup.exe".</summary>
    public static string Setup(string version) => $"{Package}_{version}{SetupSuffix}";

    /// <summary>"tsufiles_26.12.0901_windows-x64-portable.zip".</summary>
    public static string Portable(string version) => $"{Package}_{version}_windows-x64-portable.zip";

    /// <summary>True for a setup file in the new format ("tsufiles_&lt;ver&gt;_windows-x64-setup.exe").</summary>
    public static bool IsSetup(string name) =>
        name.StartsWith(Package + "_", StringComparison.Ordinal) && name.EndsWith(SetupSuffix, StringComparison.Ordinal)
        && name.Length > Package.Length + 1 + SetupSuffix.Length;

    /// <summary>Bộ cài tên cũ cho trình cập nhật 2.4.x: "tsudev-files-26.12.0901-win-Setup.exe".</summary>
    public static string LegacySetup(string version) => $"{ForkDefaults.ReleaseFilePrefix}-{version}-win-Setup.exe";

    /// <summary>"tsudev-files-26.12.0901-win-Portable.zip".</summary>
    public static string LegacyPortable(string version) => $"{ForkDefaults.ReleaseFilePrefix}-{version}-win-Portable.zip";

    /// <summary>"tsudev-files-26.12.0901-SHA256SUMS.txt".</summary>
    public static string LegacyChecksums(string version) => $"{ForkDefaults.ReleaseFilePrefix}-{version}-SHA256SUMS.txt";
}
