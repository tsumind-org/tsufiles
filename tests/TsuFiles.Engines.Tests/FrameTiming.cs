// How long each frame of an animation shows, the way players time it.

using ImageMagick;

namespace TsuFiles.Engines.Tests;

internal static class FrameTiming
{
    /// <summary>
    /// Each frame's delay in milliseconds: the delay in the reader's own ticks per second. Magick.NET 15.1.1 reads WebP
    /// delays in milliseconds where 15.1.0 gave hundredths of a second, for the same file (ANMF 200, 300, 400 ms); the
    /// time is what the file says and what is compared.
    /// </summary>
    public static IEnumerable<double> Milliseconds(IEnumerable<IMagickImage<byte>> frames) =>
        frames.Select(f => f.AnimationDelay * 1000.0 / (f.AnimationTicksPerSecond > 0 ? f.AnimationTicksPerSecond : 100));
}
