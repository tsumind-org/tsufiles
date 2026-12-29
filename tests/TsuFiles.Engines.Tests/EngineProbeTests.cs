// Engine checks that must not hang on a network share on the PATH that doesn't answer.

using TsuFiles.Engines.Infrastructure;

namespace TsuFiles.Engines.Tests;

public class EngineProbeTests
{
    [Theory]
    [InlineData(@"\\server\share\tools\bin", @"\\server\share")]
    [InlineData(@"\\server\share", @"\\server\share")]
    [InlineData(@"\\server\share\", @"\\server\share")]
    [InlineData(@"\\server", @"\\server")]
    [InlineData(@"C:\Tools\bin", null)]
    [InlineData(@"\\?\C:\Tools", null)]
    [InlineData(@"\\.\pipe\x", null)]
    [InlineData("/usr/local/bin", null)]
    [InlineData("", null)]
    public void Network_folders_on_the_path_are_recognised(string folder, string? share) =>
        Assert.Equal(share, EngineEnvironment.ShareOf(folder));
}
