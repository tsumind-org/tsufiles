// Every format TsuFiles knows can be converted (phiếu TG4 G4f): a format whose engine left must leave FormatRegistry too,
// or it shows in pickers, donuts and /dinh-dang/ with nothing behind it.

using TsuFiles.Core.Formats;

namespace TsuFiles.Engines.Tests;

public class RegistryCoverageTests(EngineFixture fx) : IClassFixture<EngineFixture>
{
    [Fact]
    public void Every_known_format_is_the_source_of_an_edge()
    {
        var sources = fx.Converters.SelectMany(c => c.Edges).Select(e => e.From).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var orphans = FormatRegistry.Known.Where(f => f.Id != FormatRegistry.Folder && !sources.Contains(f.Id)).Select(f => f.Id);
        Assert.Equal("", string.Join(" ", orphans));
    }

    [Fact]
    public void Every_writable_format_is_the_target_of_an_edge()
    {
        // A signed envelope (P7M) opens into any format: its edges say nothing about what TsuFiles writes.
        var targets = fx.Converters.SelectMany(c => c.Edges).Where(e => e.From != "p7m").Select(e => e.To)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var orphans = FormatRegistry.Known.Where(f => f.Writable && f.Id != FormatRegistry.Folder && !targets.Contains(f.Id))
            .Select(f => f.Id);
        Assert.Equal("", string.Join(" ", orphans));
    }
}
