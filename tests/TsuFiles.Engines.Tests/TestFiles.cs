// Small inputs shared by the tests: a picture of one colour and the parts of a package.

using System.IO.Compression;
using System.Text;
using ImageMagick;

namespace TsuFiles.Engines.Tests;

internal static class TestFiles
{
    /// <summary>A PNG of the given size and colour.</summary>
    public static byte[] Png(uint width, uint height, MagickColor color)
    {
        using var image = new MagickImage(color, width, height);
        return image.ToByteArray(MagickFormat.Png);
    }

    /// <summary>Adds a text part to a package.</summary>
    public static void Entry(ZipArchive zip, string name, string text)
    {
        using var writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false));
        writer.Write(text);
    }
}
