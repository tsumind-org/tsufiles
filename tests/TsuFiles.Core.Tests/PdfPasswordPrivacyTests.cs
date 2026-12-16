// A preset's PDF password stays in the library: it is left out of history and of an export, and a retry from history
// never writes the PDF without it. On disk it is encrypted where the system can (ISecretProtector).

using TsuFiles.Core.Conversion;
using TsuFiles.Core.History;
using TsuFiles.Core.Platform;
using TsuFiles.Core.Presets;
using TsuFiles.Core.Settings;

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
    public void An_export_leaves_passwords_out()
    {
        using var dir = new TempDir();
        var store = new UserDataStore(dir.Path);
        store.Load();
        store.Presets.Add(Locked());
        var bundle = Path.Combine(dir.Path, "bundle.json");

        store.Export(bundle);

        Assert.DoesNotContain("secret-1234", File.ReadAllText(bundle));
        Assert.Equal("secret-1234", store.FindPreset("locked")!.Pdf.Password);
        using var other = new TempDir();
        var target = new UserDataStore(other.Path);
        target.Load();
        target.Import(bundle);
        Assert.False(target.FindPreset("locked")!.Pdf.PasswordLeftOut);
    }

    /// <summary>Not encryption: shows which text went through it, and refuses that of another "user".</summary>
    private sealed class FakeProtector(string user, bool works = true) : ISecretProtector
    {
        public string? Protect(string secret) =>
            works ? $"fake:{user}:" + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(secret)) : null;

        public string? Unprotect(string stored) => stored.StartsWith($"fake:{user}:", StringComparison.Ordinal)
            ? System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(stored[$"fake:{user}:".Length..]))
            : null;
    }

    private static UserDataStore Open(TempDir dir, ISecretProtector? secrets)
    {
        var store = new UserDataStore(dir.Path, secrets: secrets);
        store.Load();
        return store;
    }

    private static string PresetFile(TempDir dir) => File.ReadAllText(Path.Combine(dir.Path, "presets.json"));

    [Fact]
    public void The_preset_file_holds_the_password_encrypted_and_reads_it_back()
    {
        using var dir = new TempDir();
        var store = Open(dir, new FakeProtector("a"));
        store.Presets.Add(Locked());
        store.SaveLibrary();

        Assert.DoesNotContain("secret-1234", PresetFile(dir));
        Assert.Equal("secret-1234", store.FindPreset("locked")!.Pdf.Password);
        var again = Open(dir, new FakeProtector("a")).FindPreset("locked")!.Pdf;
        Assert.Equal(("secret-1234", null, false), (again.Password, again.ProtectedPassword, again.PasswordLeftOut));
    }

    [Fact]
    public void A_password_stored_as_text_by_an_older_version_is_encrypted_on_loading()
    {
        using var dir = new TempDir();
        var old = Open(dir, null);
        old.Presets.Add(Locked());
        old.SaveLibrary();
        Assert.Contains("secret-1234", PresetFile(dir));

        // Encryption that fails keeps the password as before rather than losing it, on loading and on saving.
        var failing = Open(dir, new FakeProtector("a", works: false));
        Assert.Equal("secret-1234", failing.FindPreset("locked")!.Pdf.Password);
        failing.SaveLibrary();
        Assert.Contains("secret-1234", PresetFile(dir));
        Assert.False(Open(dir, null).FindPreset("locked")!.Pdf.PasswordLeftOut);

        Assert.Equal("secret-1234", Open(dir, new FakeProtector("a")).FindPreset("locked")!.Pdf.Password);
        Assert.DoesNotContain("secret-1234", PresetFile(dir));
    }

    [Fact]
    public void A_file_from_another_user_keeps_the_encrypted_password_and_refuses_to_run_without_it()
    {
        using var dir = new TempDir();
        var first = Open(dir, new FakeProtector("a"));
        first.Presets.Add(Locked());
        first.SaveLibrary();

        var other = Open(dir, new FakeProtector("b"));
        var pdf = other.FindPreset("locked")!.Pdf;
        Assert.Equal(("", true, true), (pdf.Password, pdf.PasswordLeftOut, pdf.FinishesPdf));
        other.SaveLibrary();
        var bundle = Path.Combine(dir.Path, "bundle.json");
        other.Export(bundle);
        Assert.DoesNotContain("fake:", File.ReadAllText(bundle));

        Assert.Equal("secret-1234", Open(dir, new FakeProtector("a")).FindPreset("locked")!.Pdf.Password);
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
