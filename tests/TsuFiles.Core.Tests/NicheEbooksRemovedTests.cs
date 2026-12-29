using TsuFiles.Core.Formats;
using TsuFiles.Core.Presets;
using TsuFiles.Core.Profiles;
using TsuFiles.Core.Settings;

namespace TsuFiles.Core.Tests;

/// <summary>
/// Settings schema 87 (Phase TG4 G4d): Kobo KEPUB, comic book archives (CBZ, CBR, CB7, CBT, CBC), HTMLZ / TXTZ and
/// Kindle Print Replica (AZW4) are no longer formats of TsuFiles. Phase TG8c took the other e-books.
/// </summary>
public class NicheEbooksRemovedTests
{
    internal static readonly string[] RemovedPresets = ["to-kepub", "to-cbz"];

    internal static readonly string[] RemovedFormats = ["kepub", "cbz", "cbr", "cb7", "cbt", "cbc", "htmlz", "txtz", "azw4"];

    /// <summary>
    /// <paramref name="profiles"/> as schemas 82, 83, 86 and 87 leave them: <see cref="LivePhotoCreationRemovedTests.AsSchema86"/>,
    /// then without the KEPUB and CBZ slots. Written out here, never by the migration itself.
    /// </summary>
    internal static List<ToolbarProfile> AsSchema87(List<ToolbarProfile> profiles)
    {
        var result = LivePhotoCreationRemovedTests.AsSchema86(profiles);
        foreach (var profile in result)
        {
            profile.PresetIds.RemoveAll(RemovedPresets.Contains);
        }
        return result;
    }

    private static Preset Made(string id) => new() { Id = id, Name = id[3..].ToUpperInvariant(), TargetFormat = id[3..] };

    [Fact]
    public void The_formats_are_gone_and_so_is_every_other_e_book()
    {
        foreach (var id in RemovedFormats.Concat(["epub", "mobi", "azw3", "azw", "prc", "fb2"]))
        {
            Assert.Null(FormatRegistry.FindById(id));
            Assert.Null(FormatRegistry.FindByExtension(id));
        }
        Assert.Null(FormatRegistry.Detect("novel.kepub.epub"));
    }
}
