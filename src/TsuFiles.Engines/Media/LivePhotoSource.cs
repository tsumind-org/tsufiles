// The video of a Live / Motion Photo, copied into the job's work directory: the photo and the MOV next to it are only
// read.

using System.Xml;
using ImageMagick;
using Microsoft.Extensions.Logging;
using TsuFiles.Core.Conversion;

namespace TsuFiles.Engines.Media;

internal static class LivePhotoSource
{
    private const long MaxVideoBytes = 512L * 1024 * 1024;

    /// <summary>
    /// Copies the video of <paramref name="input"/> (format <paramref name="from"/>) into
    /// <paramref name="workDirectory"/>: the video appended to an Android Motion Photo or the MOV next to an iPhone
    /// photo with the same name and content identifier.
    /// </summary>
    /// <returns>The copy, and the iPhone MOV it was copied from (null for the others): no output may replace it.</returns>
    /// <exception cref="ConversionRefusedException"><c>error.no_motion_photo</c>: the photo has no video TsuFiles can read.</exception>
    public static async Task<(string Video, string? Companion)> ExtractAsync(string input, string from, string workDirectory,
        ILogger logger, CancellationToken ct)
    {
        // Stale or broken metadata: the reason goes to the log, the user gets the plain message.
        // Metadata of one kind that can't be read doesn't keep the other from being looked at.
        string? reason = null;
        try
        {
            if (await CopyEmbeddedAsync(input, workDirectory, ct) is { } embedded)
                return (embedded, null);
        }
        catch (Exception ex) when (Unreadable(ex))
        {
            reason = ex.Message;
        }
        try
        {
            if (from is "jpg" or "heic" && PairedMovie(input) is { } companion)
                return (await CopyFileAsync(companion, workDirectory, ct), companion);
        }
        catch (Exception ex) when (Unreadable(ex))
        {
            reason ??= ex.Message;
        }
        if (reason is not null)
            logger.LogInformation("{File}: no motion video ({Reason})", input, reason);
        throw new ConversionRefusedException("error.no_motion_photo");
    }

    private static bool Unreadable(Exception ex) => ex is InvalidDataException or XmlException or EndOfStreamException;

    private static async Task<string?> CopyEmbeddedAsync(string input, string workDirectory, CancellationToken ct)
    {
        await using var file = File.OpenRead(input);
        if (MotionPhoto.FindVideo(file) is not { } video)
            return null;
        if (video.Length > MaxVideoBytes)
            throw new InvalidDataException("Motion Photo video exceeds 512 MiB.");
        var output = Path.Combine(workDirectory, Guid.NewGuid().ToString("N") + ".mp4");
        await using var target = File.Create(output);
        file.Position = video.Offset;
        await MovieBoxes.CopyRangeAsync(file, target, video.Length, ct);
        return output;
    }

    /// <summary>
    /// The MOV saved next to an iPhone photo (IMG_0001.HEIC + IMG_0001.MOV), when both carry the same content
    /// identifier: a same-named video alone is not enough.
    /// </summary>
    private static string? PairedMovie(string input)
    {
        string? id;
        try
        {
            id = AppleLivePhoto.ImageIdentifier(input);
        }
        catch (MagickException)
        {
            return null;
        }
        if (id is null)
            return null;
        var full = Path.GetFullPath(input);
        var name = Path.GetFileNameWithoutExtension(full);
        var movies = Directory.EnumerateFiles(Path.GetDirectoryName(full)!)
            .Where(p => Path.GetExtension(p).Equals(".mov", StringComparison.OrdinalIgnoreCase)
                        && Path.GetFileNameWithoutExtension(p).Equals(name, StringComparison.OrdinalIgnoreCase))
            .ToList();
        return movies.Count == 1 && id.Equals(AppleLivePhoto.MovieIdentifier(movies[0]), StringComparison.OrdinalIgnoreCase)
            ? movies[0]
            : null;
    }

    /// <summary>Copies the iPhone MOV, so the conversion reads a copy and never the user's file it might be told to replace.</summary>
    private static async Task<string> CopyFileAsync(string path, string workDirectory, CancellationToken ct)
    {
        await using var source = File.OpenRead(path);
        if (source.Length <= 0 || source.Length > MaxVideoBytes)
            throw new InvalidDataException("The Live Photo video is empty or too large.");
        var copy = Path.Combine(workDirectory, Guid.NewGuid().ToString("N") + ".mov");
        await using var target = File.Create(copy);
        await MovieBoxes.CopyRangeAsync(source, target, source.Length, ct);
        return copy;
    }
}
