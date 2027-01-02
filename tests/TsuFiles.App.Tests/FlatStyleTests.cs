// Kiểu phẳng hoàn toàn (ADR-0074, DESIGN_SYSTEM 5.1): giao diện của app và bộ cài không có bóng, không gradient, không làm mờ.
// Quét mã nguồn nên bắt được cả chỗ vẽ tay (vòng thao tác) lẫn chỗ khai trong XAML.

using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace TsuFiles.App.Tests;

public sealed partial class FlatStyleTests
{
    [GeneratedRegex(@"BoxShadow|DropShadow|BlurEffect|(Linear|Radial|Conic)Gradient|AcrylicBlur|ExperimentalAcrylic|SoftShadow")]
    private static partial Regex NotFlat();

    [Theory]
    [InlineData("TsuFiles.App")]
    [InlineData("TsuFiles.Setup")]
    public void Interface_has_no_shadow_gradient_or_blur(string project)
    {
        var root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Here())!, "..", "..", "src", project));
        var files = Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories)
            .Where(f => f.EndsWith(".axaml", StringComparison.Ordinal) || f.EndsWith(".cs", StringComparison.Ordinal))
            .Where(f => !Path.GetRelativePath(root, f).Split(Path.DirectorySeparatorChar).Any(d => d is "bin" or "obj"))
            .ToList();
        Assert.True(files.Count > 10, $"chỉ thấy {files.Count} tệp trong {root}");
        var found = files.SelectMany(f => File.ReadLines(f).Select((line, i) => (line, i))
                .Where(x => NotFlat().IsMatch(x.line))
                .Select(x => $"{Path.GetRelativePath(root, f)}:{x.i + 1} {x.line.Trim()}"))
            .ToList();
        Assert.True(found.Count == 0, string.Join('\n', found));
    }

    private static string Here([CallerFilePath] string path = "") => path;
}
