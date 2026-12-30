// Reads source pictures with ImageMagick, for the engines that take a raster image as input.

using ImageMagick;

namespace TsuFiles.Engines.Magick;

/// <summary>Opens pictures for conversion.</summary>
internal static class ImageReader
{
    /// <summary>The pictures TsuFiles converts.</summary>
    public static readonly IReadOnlyList<string> Formats = ["png", "jpg", "webp", "tiff", "bmp", "gif", "heic"];

    /// <summary>
    /// The pages of the picture at <paramref name="path"/>: every page of a TIFF, the first frame of an animation
    /// (<paramref name="formatId"/> GIF or WebP).
    /// </summary>
    public static MagickImageCollection Read(string path, string formatId)
    {
        var images = new MagickImageCollection();
        try
        {
            images.Read(path);
            if (formatId is "gif" or "webp" && images.Count > 1)
            {
                // Coalesced first: a frame can be smaller than the canvas it is drawn on.
                images.Coalesce();
                while (images.Count > 1)
                {
                    var last = images[^1];
                    images.RemoveAt(images.Count - 1);
                    last.Dispose();
                }
            }
            return images;
        }
        catch
        {
            images.Dispose();
            throw;
        }
    }

    /// <summary>Turns the picture the way its EXIF orientation says it is seen.</summary>
    public static void Upright(IMagickImage<byte> image)
    {
        var turned = image.Orientation is not (Orientation.TopLeft or Orientation.Undefined);
        image.AutoOrient();
        // The small preview kept in the EXIF data still shows the picture as it was.
        if (turned && image.GetExifProfile() is { } exif && exif.ThumbnailLength > 0)
        {
            exif.RemoveThumbnail();
            image.SetProfile(exif);
        }
    }
}
