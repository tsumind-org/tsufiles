// A preset's PDF password is left out of the history, and a retry from there never writes the PDF without it.

using TsuFiles.Core.Conversion;
using TsuFiles.Core.History;
using TsuFiles.Core.Presets;

namespace TsuFiles.Core.Tests;

public class PdfPasswordPrivacyTests
{
    private static Preset Locked() => new() { Id = "locked", TargetFormat = "pdf", Pdf = { Password = "secret-1234" } };

    [Fact]
    public async Task History_keeps_no_password_but_remembers_one_was_there()
    {
        using var dir = new TempDir();
        await using var queue = new JobQueue(new ConverterCatalog([new FakeConverter("magick", new ConversionEdge("jpg", "pdf")) { Throw = true }]));
        var preset = Locked();
        var job = new ConversionJob([dir.File("a.jpg")], preset, "Test");
        await queue.RunAsync(job);

        var entry = HistoryEntry.From(job);

        Assert.Equal("", entry.Preset!.Pdf.Password);
        Assert.True(entry.Preset.Pdf.PasswordLeftOut);
        Assert.Equal("secret-1234", preset.Pdf.Password);
    }

    [Fact]
    public async Task A_password_encrypted_elsewhere_refuses_the_job_and_says_why()
    {
        using var dir = new TempDir();
        await using var queue = new JobQueue(new ConverterCatalog([new FakeConverter("magick", new ConversionEdge("jpg", "pdf"))]));
        var copied = new Preset { Id = "locked", TargetFormat = "pdf", Pdf = { ProtectedPassword = "fake:b:AAAA", PasswordLeftOut = true } };
        var job = new ConversionJob([dir.File("a.jpg")], copied, "Test");

        await queue.RunAsync(job);

        Assert.Equal(JobState.Failed, job.State);
        Assert.Equal("error.pdf_password_elsewhere", job.Files[0].ErrorKey);
        Assert.False(File.Exists(Path.Combine(dir.Path, "a.pdf")));
    }

    [Fact]
    public async Task A_retry_without_its_password_fails_and_writes_no_pdf()
    {
        using var dir = new TempDir();
        await using var queue = new JobQueue(new ConverterCatalog([new FakeConverter("magick", new ConversionEdge("jpg", "pdf"))]));
        var fromHistory = Locked().WithoutPassword(mark: true);
        var job = new ConversionJob([dir.File("a.jpg")], fromHistory, "Test");

        await queue.RunAsync(job);

        Assert.Equal(JobState.Failed, job.State);
        Assert.Equal("error.pdf_password_gone", job.Files[0].ErrorKey);
        Assert.False(File.Exists(Path.Combine(dir.Path, "a.pdf")));
    }
}
