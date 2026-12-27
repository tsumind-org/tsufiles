// Saves the bytes a browser (or another app that holds a file only in memory) handed over with a drag. Nothing here goes
// over the network: a drag that brought only an address is refused (ADR-0014). Whatever arrives is named by what it
// really is, never replaces an existing file, and programs are refused instead of saved.

using TsuFiles.Core.Conversion;
using TsuFiles.Core.Platform;

namespace TsuFiles.Core.Web;

public sealed class WebFileSaver
{
    /// <summary>Largest file TsuFiles saves from a drag.</summary>
    public const long DefaultMaxBytes = 2L * 1024 * 1024 * 1024;

    public long MaxBytes { get; init; } = DefaultMaxBytes;

    /// <summary>Least time between two progress reports while bytes arrive.</summary>
    public TimeSpan ReportInterval { get; init; } = TimeSpan.FromMilliseconds(100);

    /// <summary>How long the source app may go without handing over anything.</summary>
    public TimeSpan StallTimeout { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Writes <paramref name="source"/> into <paramref name="folder"/> as <paramref name="name"/> (sanitized, renamed to
    /// what the first bytes are, numbered when taken) and returns the path. A file cut short by an error is deleted.
    /// The saved file carries the Mark of the Web, as a browser's download would.
    /// </summary>
    /// <exception cref="ConversionRefusedException">A program, or a file over <see cref="MaxBytes"/>.</exception>
    public async Task<string> SaveAsync(Stream source, string folder, string name, string? mime, long? length,
        IProgress<TransferProgress>? progress, CancellationToken cancellationToken)
    {
        // Every chunk would flood the UI: a report at most every ReportInterval, and the last one always.
        TimeSpan? lastReport = null;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        void Report(long bytes, bool final = false)
        {
            if (progress is null || (!final && lastReport is { } last && clock.Elapsed - last < ReportInterval))
                return;
            lastReport = clock.Elapsed;
            progress.Report(new TransferProgress(bytes, length is > 0 ? length : null));
        }

        var head = new byte[WebFormats.SniffLength];
        var headLength = await ReadAtLeastAsync(source, head, cancellationToken);
        if (WebFormats.LooksLikeProgram(head.AsSpan(0, headLength)))
            throw new ConversionRefusedException("error.web_blocked");

        name = WebFormats.NameFor(WebFileNames.Sanitize(name), head.AsSpan(0, headLength), mime);
        if (WebFileNames.IsBlocked(name))
            throw new ConversionRefusedException("error.web_blocked");

        var file = WebFileNames.CreateUnique(folder, name, out var path);
        try
        {
            await using (file)
            {
                await file.WriteAsync(head.AsMemory(0, headLength), cancellationToken);
                long total = headLength;
                Report(total);
                var buffer = new byte[1 << 16];
                while (true)
                {
                    var read = await ReadWithStallTimeoutAsync(source, buffer, cancellationToken);
                    if (read == 0)
                        break;
                    total += read;
                    if (total > MaxBytes)
                        throw new ConversionRefusedException("error.web_too_large", Megabytes(total));
                    await file.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                    Report(total);
                }
                Report(total, final: true);
            }
            MarkOfTheWeb.TryWrite(path, MarkOfTheWeb.Internet());
            return path;
        }
        catch
        {
            TryDelete(path);
            throw;
        }
    }

    private async Task<int> ReadAtLeastAsync(Stream source, byte[] buffer, CancellationToken cancellationToken)
    {
        var total = 0;
        while (total < buffer.Length)
        {
            var read = await ReadWithStallTimeoutAsync(source, buffer.AsMemory(total), cancellationToken);
            if (read == 0)
                break;
            total += read;
        }
        return total;
    }

    private async Task<int> ReadWithStallTimeoutAsync(Stream source, Memory<byte> buffer, CancellationToken cancellationToken)
    {
        using var stall = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        stall.CancelAfter(StallTimeout);
        try
        {
            return await source.ReadAsync(buffer, stall.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ConversionRefusedException("error.web_timeout");
        }
        catch (Exception ex) when (ex is IOException)
        {
            throw new ConversionRefusedException("error.web_download_failed", ex.Message);
        }
    }

    private static string Megabytes(long bytes) => $"{bytes / (1024.0 * 1024):0} MB";

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
