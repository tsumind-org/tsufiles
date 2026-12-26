// "Crop video" (#830): the ratios, the group on the video donut of a new install, and how existing libraries get it
// (settings schema 59: the library only, no slot).

using TsuFiles.Core.Presets;
using TsuFiles.Core.Settings;

namespace TsuFiles.Core.Tests;

public class VideoCropTests
{
    private static readonly string[] CropIds =
        ["crop-video", "crop-video-auto", "crop-video-16-9", "crop-video-9-16", "crop-video-4-3", "crop-video-1-1", "crop-video-21-9"];

    [Theory]
    [InlineData("16:9", true, 16, 9)]
    [InlineData("9:16", true, 9, 16)]
    [InlineData("1:1", true, 1, 1)]
    [InlineData("auto", false, 0, 0)]
    [InlineData("", false, 0, 0)]
    [InlineData(null, false, 0, 0)]
    [InlineData("16:0", false, 0, 0)]
    [InlineData("-4:3", false, 0, 0)]
    [InlineData("16:9:1", false, 0, 0)]
    [InlineData("1000:1", false, 0, 0)]
    public void Ratios_are_two_whole_numbers(string? frame, bool ok, int width, int height)
    {
        Assert.Equal(ok, VideoCrop.TryParseRatio(frame, out var w, out var h));
        if (ok)
            Assert.Equal((width, height), (w, h));
        Assert.Equal(ok || frame == VideoCrop.Auto, VideoCrop.Crops(frame));
    }

    [Fact]
    public void Every_offered_ratio_reads()
    {
        Assert.All(VideoCrop.Ratios, r => Assert.True(VideoCrop.TryParseRatio(r, out _, out _), r));
    }
}
