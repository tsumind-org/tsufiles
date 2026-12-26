// The everyday media tools of settings schema 37: their presets, how existing libraries get them, and the queue
// joining videos, audio files and pictures into one file.

using TsuFiles.Core.Conversion;
using TsuFiles.Core.Presets;
using TsuFiles.Core.Profiles;
using TsuFiles.Core.Settings;

namespace TsuFiles.Core.Tests;

public class MediaToolTests
{
    private static readonly string[] ToolIds =
        ["compress-image", "compress-video", "video-from-images", "extract-audio", "merge-videos", "compress-audio", "merge-audio", "remove-metadata"];

    private static Preset BuiltIn(string id) => BuiltInData.CreatePresets().Single(p => p.Id == id);

    private static async Task<ConversionJob> Run(JobQueue queue, IReadOnlyList<string> sources, Preset preset)
    {
        var job = new ConversionJob(sources, preset, "Test");
        await queue.RunAsync(job);
        return job;
    }

    [Fact]
    public void Slides_and_fades_stay_within_their_limits()
    {
        var media = new MediaOptions { SlideSeconds = 1.5 };
        Assert.Equal(0.75, media.FadeDuration); // at most half of the time a picture is shown
        Assert.Equal(1, new MediaOptions { SlideSeconds = 3 }.FadeDuration);
        media.Crossfade = false;
        Assert.Equal(0, media.FadeDuration);
        Assert.Equal(MediaOptions.MaxSlideSeconds, new MediaOptions { SlideSeconds = 1e9 }.SlideDuration);
        Assert.Equal(3, new MediaOptions { SlideSeconds = double.NaN }.SlideDuration);
    }

    /// <summary>A browser download that never arrives.</summary>
    private sealed class FailingFetcher : ISourceFetcher
    {
        public bool Fetches(string source) => source.StartsWith("web/", StringComparison.Ordinal);

        public Task<string> FetchAsync(string source, IProgress<TransferProgress> progress, CancellationToken cancellationToken) =>
            throw new IOException("gone");

        public void Release(ConversionJob job)
        {
        }
    }
}
