using TsuFiles.Core.Formats;
using TsuFiles.Core.Presets;
using TsuFiles.Core.Profiles;
using TsuFiles.Core.Settings;

namespace TsuFiles.Core.Tests;

/// <summary>
/// Settings schema 88 (Phase TG4 G4e): the Korean ALZip archives (ALZ, EGG) are no longer formats TsuFiles unpacks.
/// ZIP, 7Z, RAR, TAR and the other archives 7-Zip reads stay.
/// </summary>
public class KoreanArchivesRemovedTests
{
    private static readonly string[] Extensions = ["alz", "egg"];

    [Fact]
    public void The_removed_formats_are_unknown_and_the_main_archives_stay()
    {
        foreach (var extension in Extensions)
        {
            Assert.Null(FormatRegistry.FindById(extension));
            Assert.Null(FormatRegistry.FindByExtension(extension));
        }
        foreach (var id in new[] { "zip", "7z", "rar", "tar", "tgz", "lz" })
            Assert.NotNull(FormatRegistry.FindById(id));
        Assert.All(BuiltInData.CreateProfiles(), p => Assert.DoesNotContain(p.Extensions, Extensions.Contains));
    }
}
