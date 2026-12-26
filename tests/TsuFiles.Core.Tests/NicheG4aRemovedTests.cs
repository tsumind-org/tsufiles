using TsuFiles.Core.Formats;
using TsuFiles.Core.Presets;
using TsuFiles.Core.Profiles;
using TsuFiles.Core.Settings;

namespace TsuFiles.Core.Tests;

/// <summary>
/// Settings schema 84 (Phase TG4 G4a): game packs (Minecraft, Modrinth), Tajima embroidery (DST), Garmin FIT activities
/// and ANSYS Workbench archives (WBPZ) are no longer formats TsuFiles converts.
/// </summary>
public class NicheG4aRemovedTests
{
    private static readonly string[] Presets = ["to-mcpack", "to-mcaddon", "to-mcworld", "to-mctemplate", "to-mrpack"];
    private static readonly string[] Extensions = ["mcpack", "mcaddon", "mcworld", "mctemplate", "mrpack", "dst", "fit", "wbpz"];

    [Fact]
    public void The_removed_formats_are_unknown()
    {
        foreach (var extension in Extensions)
            Assert.Null(FormatRegistry.FindByExtension(extension));
        Assert.DoesNotContain(BuiltInData.CreatePresets(), p => Presets.Contains(p.Id) || Extensions.Contains(p.TargetFormat));
        Assert.All(BuiltInData.CreateProfiles(), p => Assert.DoesNotContain(p.Extensions, Extensions.Contains));
    }
}
