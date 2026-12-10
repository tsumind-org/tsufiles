using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Platform;
using Avalonia.VisualTree;
using TsuFiles.App.Controls;

namespace TsuFiles.App.Tests;

public class MarkdownViewTests
{
    private static MarkdownView Show(string markdown, bool skipTitle = true)
    {
        var view = new MarkdownView { Markdown = markdown, SkipTitle = skipTitle };
        new Window { Content = new ScrollViewer { Content = view }, Width = 800, Height = 600 }.Show();
        return view;
    }

    [AvaloniaFact]
    public void Third_party_notices_render_as_headings_tables_and_links()
    {
        TestServices.EnsureInitialized("en");
        using var reader = new StreamReader(AssetLoader.Open(new Uri("avares://TsuFiles/Assets/THIRD-PARTY-NOTICES.md")));
        var markdown = reader.ReadToEnd();

        var view = Show(markdown);

        var texts = view.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Inlines?.Text ?? t.Text ?? "").ToList();
        Assert.DoesNotContain(texts, t => t.StartsWith('#') || t.Contains("|---"));  // no raw Markdown left
        Assert.DoesNotContain("Third-party notices", texts);                         // the title is the page's own
        Assert.Contains("Libraries (NuGet)", texts);
        Assert.True(view.GetVisualDescendants().OfType<Grid>().Count() >= 3);     // one per table
        // TsuFiles (REL1 R2d): a project outside the allowlist is plain selectable text with its address in the tooltip, never
        // something TsuFiles opens; no link button navigates by itself.
        var plain = view.GetVisualDescendants().OfType<SelectableTextBlock>().ToList();
        Assert.Contains(plain, t => ToolTip.GetTip(t) as string == "https://github.com/AvaloniaUI/Avalonia");
        Assert.All(view.GetVisualDescendants().OfType<HyperlinkButton>(), l => Assert.Null(l.NavigateUri));
    }

    [AvaloniaFact]
    public void A_link_inside_the_allowlist_is_a_button_that_asks_first()
    {
        TestServices.EnsureInitialized("vi");

        var view = Show("See [TsuFiles](https://files.tsumind.com/) or [elsewhere](https://example.com/).\n", skipTitle: false);

        var button = Assert.Single(view.GetVisualDescendants().OfType<HyperlinkButton>());
        Assert.Null(button.NavigateUri);
        Assert.Equal("https://files.tsumind.com/", ToolTip.GetTip(button));
        Assert.Contains(view.GetVisualDescendants().OfType<SelectableTextBlock>(), t => t.Text == "elsewhere");
    }

    [AvaloniaFact]
    public void Inline_code_emphasis_and_lists_keep_their_text()
    {
        TestServices.EnsureInitialized("en");

        var view = Show("# Title\n\nUse **bold** and `code`.\n\n- one\n- two\n", skipTitle: false);

        var texts = view.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Inlines?.Text ?? t.Text ?? "").ToList();
        Assert.Contains("Title", texts);
        Assert.Contains("Use bold and code.", texts);
        Assert.Contains("•", texts);
        Assert.Contains("two", texts);
    }
}
