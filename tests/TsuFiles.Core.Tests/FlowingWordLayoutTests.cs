using TsuFiles.Core.Presets;
using TsuFiles.Core.Settings;

namespace TsuFiles.Core.Tests;

/// <summary>
/// Settings schema 90 (Phase TG6): PDF → Word lays the text out as paragraphs and tables by default. The exact layout,
/// the old default with which every preset was saved, moves to the flowing one; it stays an option.
/// </summary>
public class FlowingWordLayoutTests
{
    [Fact]
    public void Presets_saved_with_the_old_default_take_the_flowing_layout()
    {
        var presets = BuiltInData.CreatePresets();
        var mine = new Preset { Id = "my-word", TargetFormat = "docx", Pdf = { WordLayout = PdfWordLayout.Exact } };
        presets.Add(mine);
        foreach (var preset in presets)
            preset.Pdf.WordLayout = PdfWordLayout.Exact; // as schema 89 wrote them
        var profiles = BuiltInData.CreateProfiles();

        Assert.True(SettingsMigrations.ApplyToLibrary(89, presets, profiles));

        Assert.All(presets, p => Assert.Equal(PdfWordLayout.Flowing, p.Pdf.WordLayout));
        Assert.False(SettingsMigrations.ApplyToLibrary(90, presets, profiles));
    }

    [Fact]
    public void A_choice_made_after_the_change_stays()
    {
        var presets = new List<Preset> { new() { Id = "print", TargetFormat = "docx", Pdf = { WordLayout = PdfWordLayout.Exact } } };

        Assert.False(SettingsMigrations.ApplyToLibrary(90, presets, BuiltInData.CreateProfiles()));
        Assert.Equal(PdfWordLayout.Exact, presets[0].Pdf.WordLayout);
    }

    [Fact]
    public void New_presets_are_flowing()
    {
        Assert.Equal(PdfWordLayout.Flowing, new Preset().Pdf.WordLayout);
        Assert.All(BuiltInData.CreatePresets(), p => Assert.Equal(PdfWordLayout.Flowing, p.Pdf.WordLayout));
    }
}
