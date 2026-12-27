// WebFileSaver: what a browser hands over with a drag is named by what it is, capped, marked and never replaces a file;
// a drag with only an address is refused without a request (ADR-0014).

using TsuFiles.Core.Conversion;
using TsuFiles.Core.Platform;
using TsuFiles.Core.Web;

namespace TsuFiles.Core.Tests;

public sealed class WebFileSaverTests : IDisposable
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0x0D, 0x49, 0x48, 0x44, 0x52];

    private readonly TempDir _dir = new();

    /// <summary>Bytes that start like a PNG; empty for a length of 0.</summary>
    private static byte[] PngOf(int length)
    {
        var bytes = new byte[length];
        Png.AsSpan(0, Math.Min(Png.Length, length)).CopyTo(bytes);
        return bytes;
    }

    private Task<string> Save(WebFileSaver saver, Stream source, string name = "photo.png", long? length = null,
        IProgress<TransferProgress>? progress = null, CancellationToken? token = null) =>
        saver.SaveAsync(source, _dir.Path, name, null, length, progress, token ?? TestContext.Current.CancellationToken);

    [Fact]
    public async Task Bytes_a_browser_handed_over_are_named_by_what_they_are_and_programs_refused()
    {
        var ct = TestContext.Current.CancellationToken;
        var path = await WebDropItem.FromBytes("image.jpg", Png).SaveAsync(_dir.Path, new WebFileSaver(), null, ct);

        Assert.Equal(Path.Combine(_dir.Path, "image.png"), path);
        Assert.Equal(Png, await File.ReadAllBytesAsync(path, ct));
        var program = WebDropItem.FromBytes("innocent.png", "MZ\x90\0"u8.ToArray());
        Assert.Equal("error.web_blocked", (await Assert.ThrowsAsync<ConversionRefusedException>(() =>
            program.SaveAsync(_dir.Path, new WebFileSaver(), null, ct))).ErrorKey);
        Assert.Single(Directory.GetFiles(_dir.Path));
    }

    [Fact]
    public async Task Never_replaces_a_file()
    {
        File.WriteAllText(Path.Combine(_dir.Path, "report.pdf"), "mine");

        var path = await Save(new WebFileSaver(), new MemoryStream("%PDF-1.7 test"u8.ToArray()), "report.pdf");

        Assert.Equal(Path.Combine(_dir.Path, "report (2).pdf"), path);
        Assert.Equal("mine", File.ReadAllText(Path.Combine(_dir.Path, "report.pdf")));
    }

    [Fact]
    public async Task A_drag_with_only_an_address_is_refused_and_leaves_nothing_behind()
    {
        using var work = new TempDir();
        using var drop = new WebDrop([WebDropItem.FromLink("photo.png")], work.Path);
        var error = await Assert.ThrowsAsync<ConversionRefusedException>(() =>
            drop.CreateFetcher(new WebDropOptions(_dir.Path, false), new WebFileSaver())
                .FetchAsync(drop.Placeholders[0], new Progress<TransferProgress>(), TestContext.Current.CancellationToken));
        Assert.Equal("error.web_links_off", error.ErrorKey);
        Assert.Empty(Directory.GetFiles(_dir.Path));
    }

    [Fact]
    public async Task Saved_files_carry_the_mark_of_the_web()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "The Mark of the Web is a Windows (NTFS) stream.");
        Assert.SkipUnless(MarkOfTheWeb.TryWrite(_dir.File("probe.txt"), MarkOfTheWeb.Internet()), "The temp drive holds no NTFS streams.");
        var dropped = await Save(new WebFileSaver(), new MemoryStream(Png));
        Assert.Equal("[ZoneTransfer]\r\nZoneId=3\r\n", MarkOfTheWeb.Read(dropped));
    }

    [Fact]
    public void A_mark_names_only_web_addresses_without_sign_in_or_fragment()
    {
        var mark = MarkOfTheWeb.Internet(new Uri("https://user:secret@example.com/a/file.zip?x=1#part"), new Uri("file:///C:/page.html"));
        Assert.Equal("[ZoneTransfer]\r\nZoneId=3\r\nHostUrl=https://example.com/a/file.zip?x=1\r\n", mark);
    }

    [Fact]
    public async Task Refuses_a_file_over_the_size_cap_and_leaves_nothing_behind()
    {
        var error = await Assert.ThrowsAsync<ConversionRefusedException>(() =>
            Save(new WebFileSaver { MaxBytes = 10_000 }, new MemoryStream(PngOf(64 * 1024))));
        Assert.Equal("error.web_too_large", error.ErrorKey);
        Assert.Empty(Directory.GetFiles(_dir.Path));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(WebFormats.SniffLength * 4)]
    public async Task Gives_up_on_a_source_that_stalls(int handedOver)
    {
        var saver = new WebFileSaver { StallTimeout = TimeSpan.FromMilliseconds(200) };
        var error = await Assert.ThrowsAsync<ConversionRefusedException>(() => Save(saver, new StallingStream(PngOf(handedOver))));
        Assert.Equal("error.web_timeout", error.ErrorKey);
        Assert.Empty(Directory.GetFiles(_dir.Path));
    }

    [Fact]
    public async Task Cancelling_removes_the_partial_file()
    {
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        // The first report comes right after the file is created and the head written into it.
        var written = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var saving = Save(new WebFileSaver(), new StallingStream(PngOf(WebFormats.SniffLength * 4)),
            progress: new Reports(_ => written.TrySetResult()), token: cancel.Token);
        await await Task.WhenAny(written.Task, saving); // a save that fails before writing fails the test with its reason
        Assert.Single(Directory.GetFiles(_dir.Path));
        cancel.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => saving);
        Assert.Empty(Directory.GetFiles(_dir.Path)); // deleted before the cancellation reaches the caller
    }

    [Fact]
    public async Task Reports_go_only_forward_and_know_the_size_only_when_it_was_given()
    {
        var body = PngOf(300_000);
        var saver = new WebFileSaver { ReportInterval = TimeSpan.Zero };
        List<TransferProgress> sized = [], unsized = [];

        await Save(saver, new MemoryStream(body), length: body.Length, progress: new Reports(sized.Add));
        await Save(saver, new MemoryStream(body), progress: new Reports(unsized.Add));

        Assert.True(sized.Count >= 2);
        Assert.Equal(sized.Select(p => p.Bytes).Order(), sized.Select(p => p.Bytes));
        Assert.Equal(new TransferProgress(body.Length, body.Length), sized[^1]);
        Assert.All(unsized, p => Assert.Null(p.Total));
        Assert.Equal(body.Length, unsized[^1].Bytes);
    }

    [Fact]
    public async Task Reports_are_spaced_out_but_the_last_one_always_comes()
    {
        var body = PngOf(400_000);
        List<TransferProgress> reports = [];
        await Save(new WebFileSaver { ReportInterval = TimeSpan.FromHours(1) }, new MemoryStream(body), length: body.Length,
            progress: new Reports(reports.Add));
        Assert.Equal([new TransferProgress(WebFormats.SniffLength, body.Length), new TransferProgress(body.Length, body.Length)], reports);
    }

    private sealed class Reports(Action<TransferProgress> report) : IProgress<TransferProgress>
    {
        public void Report(TransferProgress value) => report(value);
    }

    /// <summary>Gives its bytes, then nothing more until the read is cancelled.</summary>
    private sealed class StallingStream(byte[] bytes) : MemoryStream(bytes)
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            var read = await base.ReadAsync(buffer, cancellationToken);
            if (read == 0)
                await Task.Delay(Timeout.Infinite, cancellationToken);
            return read;
        }
    }

    public void Dispose() => _dir.Dispose();
}
