// TsuFiles (Phase REL1 R2b, APP_INTEGRITY.md 2.6): overlay thanh tác vụ chọn đúng ảnh trong .ico của huy hiệu "bản cũ", và
// không đọc vượt tệp khi .ico sai khuôn.

using System.Buffers.Binary;
using TsuFiles.Platform.Windows;

namespace TsuFiles.Platform.Tests;

public sealed class IconDirectoryTests
{
    // Tìm gốc repo từ thư mục chạy test (không dùng CallerFilePath: dựng CI ánh xạ đường dẫn nguồn thành "/_/").
    private static string Repo()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "TsuFiles.slnx"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Không tìm thấy TsuFiles.slnx từ " + AppContext.BaseDirectory);
    }

    private static byte[] Badge(string name) =>
        File.ReadAllBytes(Path.Combine(Repo(), "src", "TsuFiles.App", "Assets", "UpdateBadge", name));

    [Theory]
    [InlineData(16, 16)]
    [InlineData(20, 20)]
    [InlineData(24, 24)]
    [InlineData(28, 32)]
    [InlineData(40, 48)]
    [InlineData(300, 256)]
    public void Picks_the_smallest_image_not_below_the_size(int size, int expected)
    {
        foreach (var name in new[] { "badge-update-warning.ico", "badge-update-critical-hc.ico" })
        {
            var image = IconDirectory.Pick(Badge(name), size);
            Assert.False(image.IsEmpty);
            // Ảnh PNG nhúng: cạnh ở IHDR (byte 16-23).
            Assert.Equal(0x89, image.Span[0]);
            Assert.Equal(expected, BinaryPrimitives.ReadInt32BigEndian(image.Span[16..]));
        }
    }

    [Fact]
    public void A_malformed_icon_gives_nothing()
    {
        Assert.True(IconDirectory.Pick([], 16).IsEmpty);
        Assert.True(IconDirectory.Pick([0, 0, 2, 0, 1, 0], 16).IsEmpty); // con trỏ chuột, không phải biểu tượng
        Assert.True(IconDirectory.Pick([0, 0, 1, 0, 5, 0], 16).IsEmpty); // khai 5 ảnh, không có mục nào

        // Một mục trỏ ra ngoài tệp.
        var ico = new byte[6 + 16 + 4];
        ico[2] = 1;
        ico[4] = 1;
        ico[6] = 16;
        BinaryPrimitives.WriteUInt32LittleEndian(ico.AsSpan(6 + 8), 100);
        BinaryPrimitives.WriteUInt32LittleEndian(ico.AsSpan(6 + 12), 22);
        Assert.True(IconDirectory.Pick(ico, 16).IsEmpty);
    }
}
