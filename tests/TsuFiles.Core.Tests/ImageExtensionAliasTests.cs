// PNG/JPEG download aliases and Krita's backups (.kra~, #1077) are recognised and learnt by image profiles without
// taking custom claims.

using TsuFiles.Core.Formats;
using TsuFiles.Core.Presets;
using TsuFiles.Core.Profiles;
using TsuFiles.Core.Settings;

namespace TsuFiles.Core.Tests;

public class ImageExtensionAliasTests
{
    [Theory]
    [InlineData("photo.jif")]
    [InlineData("photo.JIF")]
    public void Jif_is_a_jpeg_and_uses_the_image_donut(string file)
    {
        Assert.Same(FormatRegistry.Get("jpg"), FormatRegistry.Detect(file));
        Assert.Equal("images", ProfileSelector.Select(BuiltInData.CreateProfiles(), [file])?.Id);
    }

    [Theory]
    [InlineData("photo.png_large", "png")]
    [InlineData("photo.jpg_large", "jpg")]
    [InlineData("photo.PnG_LaRgE", "png")]
    [InlineData("photo.JpG_LaRgE", "jpg")]
    public void Large_image_extensions_resolve_to_the_existing_format(string file, string format) =>
        Assert.Same(FormatRegistry.Get(format), FormatRegistry.Detect(file));

    [Fact]
    public void An_unknown_large_extension_is_not_detected() =>
        Assert.Null(FormatRegistry.Detect("file.unknown_large"));

    [Fact]
    public void Fresh_image_profiles_take_both_aliases()
    {
        var profiles = BuiltInData.CreateProfiles();

        Assert.Equal("images", ProfileSelector.Select(profiles, ["photo.png_large", "photo.JpG_LaRgE"])?.Id);
    }
}
