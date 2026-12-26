// HP-GL plot files (.plt, issue #410) are a read-only vector format, learnt by existing vector donuts.

using TsuFiles.Core.Formats;
using TsuFiles.Core.Presets;
using TsuFiles.Core.Settings;

namespace TsuFiles.Core.Tests;

public class PltFormatTests
{
    [Theory]
    [InlineData("floor.plt")]
    [InlineData("cut.hpgl")]
    public void Plot_files_are_a_read_only_vector_format(string name)
    {
        var format = FormatRegistry.Detect(name)!;
        Assert.Equal(("plt", FormatCategory.Vector, false), (format.Id, format.Category, format.Writable));
    }
}
