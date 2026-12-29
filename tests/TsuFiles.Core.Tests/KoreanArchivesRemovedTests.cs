using TsuFiles.Core.Formats;
using TsuFiles.Core.Presets;
using TsuFiles.Core.Profiles;
using TsuFiles.Core.Settings;

namespace TsuFiles.Core.Tests;

/// <summary>
/// Settings schema 88 (Phase TG4 G4e): the Korean ALZip archives (ALZ, EGG) are no longer formats TsuFiles unpacks.
/// Phase TG8c took the other archives.
/// </summary>
public class KoreanArchivesRemovedTests
{
    private static readonly string[] Extensions = ["alz", "egg", "zip", "7z", "rar", "tar", "tgz", "lz"];

    [Fact]
    public void The_removed_formats_are_unknown_and_so_is_every_other_archive()
    {
        foreach (var extension in Extensions)
        {
            Assert.Null(FormatRegistry.FindById(extension));
            Assert.Null(FormatRegistry.FindByExtension(extension));
        }
        Assert.All(BuiltInData.CreateProfiles(), p => Assert.DoesNotContain(p.Extensions, Extensions.Contains));
    }
}
