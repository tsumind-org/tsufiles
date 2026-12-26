// "Merge images" (#645): the preset, its place on the images donut, how existing libraries get it (settings schema 53),
// presets files older and newer TsuFiles versions read, and the queue merging pictures into one image.

using System.Text.Json;
using TsuFiles.Core.Conversion;
using TsuFiles.Core.Presets;
using TsuFiles.Core.Profiles;
using TsuFiles.Core.Settings;

namespace TsuFiles.Core.Tests;

public class MergeImagesTests
{
    private static Preset BuiltIn(string id) => BuiltInData.CreatePresets().Single(p => p.Id == id);

    /// <summary>The images donut's back face of settings schema 37 to 52.</summary>
    private static readonly string[] BackBefore53 =
        ["tool-crop", "rotate", "flip", "remove-background", "trim-transparent", "grayscale", "to-avif", "to-gif", "merge-pdf",
            "compress-image", "remove-metadata", "zip-all"];

    [Theory]
    [InlineData("*", true)]
    [InlineData("png", true)]
    [InlineData("jpg", true)]
    [InlineData("pdf", false)]
    [InlineData("mp4", false)]
    public void Only_a_picture_target_merges_pictures(string target, bool merges)
    {
        Assert.Equal(merges, new Preset { TargetFormat = target, Image = { JoinIntoOne = true } }.JoinsImages);
        Assert.False(new Preset { TargetFormat = target }.JoinsImages);
    }

    [Fact]
    public void The_gap_stays_within_its_limits()
    {
        Assert.Equal(0, new ImageOptions { JoinGap = -5 }.JoinSpacing);
        Assert.Equal(12, new ImageOptions { JoinGap = 12 }.JoinSpacing);
        Assert.Equal(ImageOptions.MaxJoinGap, new ImageOptions { JoinGap = 1_000_000 }.JoinSpacing);
    }

    private static async Task<ConversionJob> Run(JobQueue queue, IReadOnlyList<string> sources, Preset preset)
    {
        var job = new ConversionJob(sources, preset, "Merge images");
        await queue.RunAsync(job);
        return job;
    }

}

/// <summary>Test double for the image engine's merging: records what it was given and writes the pictures' names.</summary>
internal sealed class FakeImageJoiner : IConverter, IImageJoiner
{
    public string Id => "fake-joiner";
    public string DisplayName => Id;
    public IReadOnlyList<ConversionEdge> Edges => [];
    public int MaxParallelism => 0;
    public EngineStatus GetStatus() => EngineStatus.Available();

    public Task<IReadOnlyList<string>> ConvertAsync(ConversionStep step, IProgress<double>? progress, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public HashSet<string> Unreadable { get; init; } = [];
    public HashSet<string> Unwritable { get; init; } = [];
    public Exception? Refusal { get; init; }
    public List<(string Path, string Format)> Inputs { get; } = [];
    public string? Format { get; private set; }
    public ImageOptions? Options { get; private set; }

    public bool CanRead(string format) => !Unreadable.Contains(format);
    public bool CanWrite(string format) => !Unwritable.Contains(format);

    public async Task JoinAsync(IReadOnlyList<(string Path, string Format)> inputs, string outputPath, string format, ImageOptions options,
        IProgress<double>? progress, CancellationToken cancellationToken)
    {
        // Something written first, as a real merge would: a refused one must not leave it behind.
        await File.WriteAllTextAsync(outputPath, "", cancellationToken);
        if (Refusal is not null)
            throw Refusal;
        Inputs.AddRange(inputs);
        Format = format;
        Options = options;
        await File.WriteAllTextAsync(outputPath, string.Join("|", inputs.Select(i => Path.GetFileName(i.Path))), cancellationToken);
    }
}
