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
    public void New_presets_are_flowing()
    {
        Assert.Equal(PdfWordLayout.Flowing, new Preset().Pdf.WordLayout);
        Assert.All(BuiltInData.CreatePresets(), p => Assert.Equal(PdfWordLayout.Flowing, p.Pdf.WordLayout));
    }
}
