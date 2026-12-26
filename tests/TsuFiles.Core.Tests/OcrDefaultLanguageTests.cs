using TsuFiles.Core.Presets;
using TsuFiles.Core.Settings;

namespace TsuFiles.Core.Tests;

public class OcrDefaultLanguageTests
{
    private static Preset Saved(string id, bool ocr, string language) =>
        new() { Id = id, TargetFormat = "pdf", Pdf = { Ocr = ocr, OcrLanguage = language } };

    [Fact]
    public void A_new_preset_reads_Vietnamese() => Assert.Equal("vie", new Preset().Pdf.OcrLanguage);

}

public class OfdRemovedTests
{
}
