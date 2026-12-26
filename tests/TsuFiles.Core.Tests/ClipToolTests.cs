// "Cut a clip": the range kept inside the video, the times as shown and as FFmpeg reads them, the conversion the tool
// becomes, and the preset arriving in libraries from before it (settings schema 45).

using System.Globalization;
using System.Text.Json;
using TsuFiles.Core.Conversion;
using TsuFiles.Core.Presets;
using TsuFiles.Core.Profiles;
using TsuFiles.Core.Settings;

namespace TsuFiles.Core.Tests;

public class ClipToolTests
{
    // ───────────────────────── Times ─────────────────────────

    [Theory]
    [InlineData(0, "0:00.0")]
    [InlineData(7.5, "0:07.5")]
    [InlineData(7.54, "0:07.5")]
    [InlineData(7.55, "0:07.6")]
    [InlineData(59.96, "1:00.0")]
    [InlineData(245, "4:05.0")]
    [InlineData(599.9, "9:59.9")]
    [InlineData(3725.3, "1:02:05.3")]
    [InlineData(-3, "0:00.0")]
    [InlineData(double.NaN, "0:00.0")]
    public void Times_show_as_minutes_seconds_and_tenths(double seconds, string expected) =>
        Assert.Equal(expected, ClipRange.Display(seconds));

    [Theory]
    [InlineData("ru")]
    [InlineData("ar")]
    [InlineData("de")]
    public void Times_never_take_the_languages_decimal_comma(string culture)
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo(culture);
            Assert.Equal("1:05.3", ClipRange.Display(65.3));
            Assert.Equal("65.300", ClipRange.Ffmpeg(65.3));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Theory]
    [InlineData(0, "0.000")]
    [InlineData(12.3456, "12.346")]
    [InlineData(600, "600.000")]
    [InlineData(-1, "0.000")]
    [InlineData(double.PositiveInfinity, "0.000")]
    public void Ffmpeg_reads_seconds_with_three_decimals(double seconds, string expected) =>
        Assert.Equal(expected, ClipRange.Ffmpeg(seconds));

    // ───────────────────────── The range ─────────────────────────

    [Fact]
    public void A_clip_inside_the_video_stays_as_it_is() =>
        Assert.Equal(new ClipRange(12.5, 42.5), ClipRange.Clamp(12.5, 42.5, 600));

    [Fact]
    public void The_end_never_goes_past_the_video()
    {
        var clip = ClipRange.Clamp(580, 640, 600);
        Assert.Equal(new ClipRange(580, 600), clip);
        Assert.Equal(20, clip.Length);
    }

    [Fact]
    public void The_start_is_never_before_the_video_or_after_the_end()
    {
        Assert.Equal(new ClipRange(0, 10), ClipRange.Clamp(-5, 10, 600));
        // Given the wrong way round: swapped.
        Assert.Equal(new ClipRange(10, 30), ClipRange.Clamp(30, 10, 600));
    }

    [Fact]
    public void A_clip_is_never_shorter_than_the_least_length()
    {
        Assert.Equal(new ClipRange(5, 5 + ClipRange.MinLength), ClipRange.Clamp(5, 5, 600));
        // At the very end it grows backwards.
        var atEnd = ClipRange.Clamp(600, 600, 600);
        Assert.Equal(600, atEnd.End);
        Assert.Equal(600 - ClipRange.MinLength, atEnd.Start, 6);
        // Past the end altogether: the video's last moment.
        var past = ClipRange.Clamp(700, 800, 600);
        Assert.Equal(600, past.End);
        Assert.True(past.Start < past.End);
    }

    [Fact]
    public void Without_a_known_duration_only_the_start_is_kept_at_zero()
    {
        Assert.Equal(new ClipRange(0, 30), ClipRange.Clamp(-1, 30, null));
        Assert.Equal(new ClipRange(100, 130), ClipRange.Clamp(100, 130, 0));
        Assert.Equal(new ClipRange(4, 4 + ClipRange.MinLength), ClipRange.Clamp(4, double.NaN, null));
        Assert.Equal(new ClipRange(0, 600), ClipRange.Clamp(double.NaN, double.NaN, 600));
    }

    // ───────────────────────── The conversion ─────────────────────────

    private static Preset Tool() => BuiltInData.CreatePresets().Single(p => p.Id == "tool-clip");

    [Fact]
    public void A_clip_keeps_the_videos_format_where_one_engine_writes_it_else_mp4()
    {
        var videos = new FakeConverter("ffmpeg", new ConversionEdge("mp4", "mp4"), new ConversionEdge("mkv", "mkv"), new ConversionEdge("mkv", "mp4"),
            new ConversionEdge("rm", "mp4"));
        var planner = new ConverterCatalog([videos]).CreatePlanner();

        Assert.Equal("mp4", ClipTool.TargetFor("mp4", planner));
        Assert.Equal("mkv", ClipTool.TargetFor("mkv", planner));
        Assert.Equal("mp4", ClipTool.TargetFor("rm", planner)); // RealVideo can't be written
        Assert.True(ClipTool.CanCut("rm", planner));
        Assert.False(ClipTool.CanCut("mov", planner)); // no engine reads it here
        Assert.False(ClipTool.CanCut("mp3", planner)); // not a video
    }

    // ───────────────────────── Settings schema 45 ─────────────────────────
}
