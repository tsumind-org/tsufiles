using TsuFiles.Core.Conversion;
using TsuFiles.Core.Formats;
using TsuFiles.Core.Presets;

namespace TsuFiles.Core.Tests;

public class PageRangeTests
{
    [Theory]
    [InlineData("", 5, new[] { 0, 1, 2, 3, 4 })]
    [InlineData("2", 5, new[] { 1 })]
    [InlineData("2-4", 5, new[] { 1, 2, 3 })]
    [InlineData("4-", 5, new[] { 3, 4 })]
    [InlineData("-2", 5, new[] { 0, 1 })]
    [InlineData("5,1, 3", 5, new[] { 0, 2, 4 })]
    [InlineData("4-2", 5, new[] { 1, 2, 3 })]
    [InlineData("9-12", 5, new[] { 0, 1, 2, 3, 4 })] // nothing valid → everything
    [InlineData("x, 2", 5, new[] { 1 })]
    public void Parses_ranges(string expression, int pages, int[] expected) =>
        Assert.Equal(expected, PageRange.Parse(expression, pages));
}

public class FormatRegistryTests
{
    [Theory]
    [InlineData("a.JPEG", "jpg")]
    [InlineData("b.tif", "tiff")]
    [InlineData(".DOCX", "docx")]
    [InlineData("DSCF0001.HIF", "heic")] // Fujifilm's HEIF
    public void Detects_formats(string path, string id) => Assert.Equal(id, FormatRegistry.Detect(path)?.Id);

    [Theory] // converted up to 26.12.2602
    [InlineData("notes.txt")]
    [InlineData("readme.md")]
    [InlineData("page.html")]
    [InlineData("slides.pptx")]
    [InlineData("letter.odt")]
    [InlineData("data.csv")]
    [InlineData("anim.apng")]
    [InlineData("photo.avif")]
    [InlineData("design.psd")]
    [InlineData("IMG_0001.CR2")]
    public void Formats_out_of_scope_are_not_known(string path) => Assert.Null(FormatRegistry.Detect(path));

    [Fact]
    public void Unknown_extension_is_null() => Assert.Null(FormatRegistry.Detect("x.xyz"));

    [Fact]
    public void Extensions_are_unique() =>
        Assert.Equal(
            FormatRegistry.Known.SelectMany(f => f.Extensions).Count(),
            FormatRegistry.Known.SelectMany(f => f.Extensions).Distinct(StringComparer.OrdinalIgnoreCase).Count());
}

public class BuiltInDataTests
{
    [Fact]
    public void Profiles_only_reference_existing_presets()
    {
        var ids = BuiltInData.CreatePresets().Select(p => p.Id).ToHashSet();
        foreach (var profile in BuiltInData.CreateProfiles())
            Assert.All(profile.PresetIds, id => Assert.Contains(id, ids));
    }

    /// <summary>Stands for any enum saved in the settings.</summary>
    public enum Side { None, Left90, Right90, Rotate180 }

    [Theory]
    [InlineData("\"left90\"", Side.Left90)]
    [InlineData("\"Rotate180\"", Side.Rotate180)]
    [InlineData("3", Side.Rotate180)]
    [InlineData("\"Left90, Rotate180\"", Side.None)] // flags OR'd into another value
    [InlineData("\"2\"", Side.None)] // a number in a string isn't a name
    [InlineData("\"Sideways\"", Side.None)]
    [InlineData("null", Side.None)]
    public void Saved_enum_values_are_read_by_name_and_anything_else_is_the_default(string json, Side expected)
    {
        var options = new System.Text.Json.JsonSerializerOptions { Converters = { new LenientEnumJsonConverter<Side>() } };
        Assert.Equal(expected, System.Text.Json.JsonSerializer.Deserialize<Side>(json, options));
    }

    [Theory]
    [InlineData("Group")] // saved by an earlier version, in the history
    [InlineData("Tool")]
    [InlineData("CopyToFolder")]
    [InlineData("Teleport")] // a newer one's
    public void A_preset_of_a_kind_not_known_is_never_a_conversion(string kind)
    {
        var preset = System.Text.Json.JsonSerializer.Deserialize<Preset>($$"""{ "Kind": "{{kind}}", "TargetFormat": "pdf", "SubPresetIds": ["to-pdf"] }""")!;
        Assert.Equal(PresetKind.Unknown, preset.Kind);
        Assert.False(preset.IsConversion || preset.Clone().IsConversion);
        Assert.False(BuiltInData.Offers(preset));
    }

    [Fact]
    public void Preset_ids_are_unique()
    {
        var presets = BuiltInData.CreatePresets();
        Assert.Equal(presets.Count, presets.Select(p => p.Id).Distinct().Count());
    }

    [Fact]
    public void Exactly_one_fallback_profile() =>
        Assert.Single(BuiltInData.CreateProfiles(), p => p.IsFallback);

    [Fact]
    public void Preset_targets_are_known_formats()
    {
        foreach (var preset in BuiltInData.CreatePresets())
        {
            Assert.True(preset.TargetFormat == BuiltInData.SameAsSource || FormatRegistry.FindById(preset.TargetFormat) is not null, preset.Id);
        }
    }
}
