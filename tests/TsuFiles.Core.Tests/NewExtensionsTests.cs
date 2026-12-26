// Extensions added in settings schema 33: HAR network logs (issue #328) and raw H.265 / H.264 camera
// streams (issue #301).

using TsuFiles.Core.Formats;
using TsuFiles.Core.Presets;
using TsuFiles.Core.Profiles;
using TsuFiles.Core.Settings;

namespace TsuFiles.Core.Tests;

public class NewExtensionsTests
{
    [Theory]
    [InlineData("requests.har", "har")]
    [InlineData("camera1.h265", "h265")]
    [InlineData("camera1.265", "h265")]
    [InlineData("camera1.hevc", "h265")]
    [InlineData("camera1.h264", "h264")]
    [InlineData("camera1.264", "h264")]
    public void Files_are_recognised_by_their_extension(string file, string format) =>
        Assert.Equal(format, FormatRegistry.Detect(file)?.Id);

    [Fact]
    public void New_formats_are_read_only()
    {
        foreach (var id in new[] { "h265", "h264", "har" })
        {
            var format = FormatRegistry.Get(id);
            Assert.Equal(id == "har" ? FormatCategory.Data : FormatCategory.Video, format.Category);
            Assert.False(format.Writable);
        }
    }
}
