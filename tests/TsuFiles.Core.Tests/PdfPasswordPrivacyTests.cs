// Presets saved by earlier versions could ask for a PDF password, watermark, page range and so on. TsuFiles no longer has
// those options: the history says such a job can't be run again, and never keeps the password.

using System.Text.Json;
using TsuFiles.Core.Presets;
using TsuFiles.Core.Settings;

namespace TsuFiles.Core.Tests;

public class PdfPasswordPrivacyTests
{
    private static Preset Read(string pdf, string more = "") => Assert.Single(JsonSerializer.Deserialize(
        $$"""[{"id":"old","targetFormat":"pdf","pdf":{{pdf}}{{more}}}]""", TsuFilesJsonContext.Default.ListPreset)!);

    private static string Write(Preset preset) => JsonSerializer.Serialize([preset], TsuFilesJsonContext.Default.ListPreset);

    [Theory]
    [InlineData("password")]
    [InlineData("protectedPassword")]
    public void An_old_password_is_dropped_but_the_preset_still_says_there_was_one(string key)
    {
        var preset = Read($$"""{"{{key}}":"not-a-real-one"}""");

        Assert.False(BuiltInData.Offers(preset));
        var saved = Write(preset);
        Assert.DoesNotContain("not-a-real-one", saved);
        var again = Assert.Single(JsonSerializer.Deserialize(saved, TsuFilesJsonContext.Default.ListPreset)!);
        Assert.False(BuiltInData.Offers(again)); // and so after every restart
        Assert.False(BuiltInData.Offers(again.Clone()));
    }

    [Theory]
    [InlineData("""{"passwordLeftOut":true}""")]
    [InlineData("""{"watermark":"DRAFT"}""")]
    [InlineData("""{"pageRange":"2-3"}""")]
    [InlineData("""{"pageNumbers":true}""")]
    [InlineData("""{"splitPages":true}""")]
    [InlineData("""{"removeMetadata":true}""")]
    [InlineData("""{"compression":"Ebook"}""")]
    [InlineData("""{"rotation":"Right90"}""")]
    [InlineData("""{"pageSize":"A4"}""")]
    [InlineData("""{"pagesPerSheet":2}""")]
    public void A_preset_that_asked_for_a_removed_option_is_not_run_without_it(string pdf)
    {
        var preset = Read(pdf);

        Assert.True(preset.AsksForRemovedOptions);
        Assert.False(BuiltInData.Offers(preset));
        Assert.False(BuiltInData.Offers(Assert.Single(JsonSerializer.Deserialize(Write(preset), TsuFilesJsonContext.Default.ListPreset)!)));
    }

    [Theory]
    [InlineData("{\"keepMetadata\":false}", false)]
    [InlineData("{\"grayscale\":true}", false)]
    [InlineData("{\"resize\":\"LongEdge\"}", false)]
    [InlineData("{\"rotation\":\"Right90\"}", false)]
    [InlineData("{\"flip\":\"Horizontal\"}", false)]
    [InlineData("{\"removeBackground\":true}", false)]
    [InlineData("{\"resize\":\"None\",\"customSize\":{\"width\":800,\"height\":600}}", false)]
    [InlineData("{\"resize\":\"None\",\"minShortEdge\":1200}", false)]
    [InlineData("{\"quality\":80,\"keepMetadata\":true,\"grayscale\":false,\"resize\":\"None\",\"rotation\":\"None\",\"flip\":\"None\",\"width\":1200,\"removeBackground\":false,\"customSize\":null,\"minShortEdge\":null}", true)]
    public void A_preset_that_asked_to_change_the_pictures_is_not_run_without_it(string image, bool offered) =>
        Assert.Equal(offered, BuiltInData.Offers(Read("{}", $",\"image\":{image}")));

    [Fact]
    public void A_preset_that_asked_for_pdf_a_is_not_run_without_it()
    {
        Assert.False(BuiltInData.Offers(Read("{}", ""","document":{"pdfA":true}""")));
        Assert.True(BuiltInData.Offers(Read("{}", ""","document":{"pdfA":false}""")));
    }

    [Fact]
    public void The_defaults_earlier_versions_wrote_change_nothing_and_are_not_written_again()
    {
        var preset = Read("""
            {"mergeIntoSingle":true,"splitPages":false,"pageRange":"","compression":"None","rotation":"None","pageSize":"FitImage",
             "marginMm":0,"pagesPerSheet":1,"watermark":"","pageNumbers":false,"password":"","passwordLeftOut":false,"removeMetadata":false}
            """);

        Assert.False(preset.AsksForRemovedOptions);
        Assert.True(BuiltInData.Offers(preset));
        Assert.True(preset.Pdf.MergeIntoSingle);
        Assert.DoesNotContain("password", Write(preset), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("watermark", Write(preset), StringComparison.OrdinalIgnoreCase);
    }
}
