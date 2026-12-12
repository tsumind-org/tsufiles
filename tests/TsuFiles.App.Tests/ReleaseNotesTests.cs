// The update notice says how much an update matters and what it changes, from a hidden block in the release notes.

using System.Net;
using System.Text;
using System.Text.Json;
using Avalonia.Headless.XUnit;
using Microsoft.Extensions.Logging.Abstractions;
using TsuFiles.App.Services;

namespace TsuFiles.App.Tests;

public class ReleaseNotesTests
{
    private const string Body = """
        ## What's Changed

        <!-- update
        level: required
        vi: Ngắt trang Excel được giữ khi sang PDF
        vi: Công thức hiển thị đúng
        en: Excel page breaks carry over to PDF
        -->

        ### Fixed
        """;

    [Fact]
    public void The_hidden_block_gives_the_level_and_a_line_per_change_by_language()
    {
        var note = ReleaseNotes.Parse("1.10.3", Body);

        Assert.Equal(UpdateLevel.Required, note.Level);
        Assert.Equal(["Ngắt trang Excel được giữ khi sang PDF", "Công thức hiển thị đúng"], note.In("vi"));
        Assert.Equal(["Excel page breaks carry over to PDF"], note.In("ja")); // not shipped: English
    }

    [Fact]
    public void Every_language_tsufiles_ships_has_its_lines_and_unknown_ones_are_skipped()
    {
        var note = ReleaseNotes.Parse("1.12.0", """
            <!-- update
            en: Better PDF
            vi: PDF tốt hơn
            pl: Język polski
            xx: from a newer TsuFiles
            -->
            """);

        Assert.Equal(["PDF tốt hơn"], note.In("vi"));
        Assert.Equal(["Better PDF"], note.In("pl")); // no longer shipped (phiếu TG1): English
        Assert.Equal(["Better PDF"], note.In("xx")); // not a TsuFiles language: English
    }

    [Fact]
    public void Releases_without_the_block_are_recommended_and_say_nothing()
    {
        var note = ReleaseNotes.Parse("1.9.0", "### New\n\n- Something");

        Assert.Equal(UpdateLevel.Recommended, note.Level);
        Assert.Empty(note.In("vi"));
    }

    [Fact]
    public void Someone_a_few_versions_behind_gets_every_version_and_the_highest_level()
    {
        var notes = ReleaseNotes.Between(
        [
            ("v9.9.12", "<!-- update\nlevel: optional\n-->"),   // newer than the latest the check found: not yet
            ("v9.9.11", "<!-- update\nlevel: optional\nvi: Tính năng mới\n-->"),
            ("v9.9.10", "<!-- update\nlevel: required\nvi: Bản sửa quan trọng\n-->"),
            ("v9.9.9", "no block"),
            ("v1.0.0", "<!-- update\nlevel: required\n-->"),    // older than this version
        ], current: "9.9.9", latest: "9.9.11");

        Assert.Equal(["9.9.11", "9.9.10"], notes.Select(n => n.Version));
        Assert.Equal(UpdateLevel.Required, ReleaseNotes.Highest(notes));
        Assert.Equal(UpdateLevel.Optional, ReleaseNotes.Highest([notes[0]]));
        Assert.Equal(UpdateLevel.Recommended, ReleaseNotes.Highest([]));
    }

    [AvaloniaFact] // the check publishes its answer on the UI thread
    public async Task The_check_reads_the_notes_of_every_newer_release()
    {
        var updates = new UpdateService(NullLogger<UpdateService>.Instance, new Releases());

        Assert.True(await updates.RefreshAsync(announce: false));

        Assert.Equal("99.9.11", updates.LatestVersion);
        Assert.Equal(["99.9.11", "99.9.10"], updates.Notes.Select(n => n.Version));
        Assert.True(updates.IsRequired);
        Assert.Contains("• Bản sửa quan trọng", UpdateTexts.Changes(updates, new VietnameseOnly()));
    }

    private sealed class VietnameseOnly : TsuFiles.Core.Localization.ILocalizer
    {
        public string Language => "vi";
        public string this[string key] => key;
        public string Format(string key, params object[] args) => key;
        public event EventHandler? LanguageChanged { add { } remove { } }
    }

    /// <summary>GitHub with 99.9.11 as the latest release, 99.9.10 required, a draft and an older release.</summary>
    private sealed class Releases : HttpMessageHandler
    {
        private static object Release(string tag, string body, bool draft = false) =>
            new { tag_name = tag, body, draft, prerelease = false, assets = Array.Empty<object>() };

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            object? answer = path.EndsWith("/releases/latest", StringComparison.Ordinal)
                ? Release("v99.9.11", "<!-- update\nlevel: optional\nvi: Tính năng mới\n-->")
                : path.EndsWith("/releases", StringComparison.Ordinal)
                    ? new[]
                    {
                        Release("v99.9.12", "<!-- update\nlevel: optional\n-->", draft: true),
                        Release("v99.9.11", "<!-- update\nlevel: optional\nvi: Tính năng mới\n-->"),
                        Release("v99.9.10", "<!-- update\nlevel: required\nvi: Bản sửa quan trọng\n-->"),
                        Release("v1.0.0", "old"),
                    }
                    : null;
            return Task.FromResult(answer is null
                ? new HttpResponseMessage(HttpStatusCode.NotFound)
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(answer), Encoding.UTF8, "application/json") });
        }
    }
}
