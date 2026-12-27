// Files dragged out of a web browser (or another app that holds them only in memory): what they will be called, and
// how they get onto disk. They are saved when their conversion runs (WebDropFetcher), not when they are dropped, so
// the donut opens at once and saving shows its progress and errors like any conversion.

using TsuFiles.Core.Conversion;
using TsuFiles.Core.Platform;
using TsuFiles.Core.Presets;

namespace TsuFiles.Core.Web;

/// <summary>One file a drag brought from a browser, not saved yet.</summary>
public abstract class WebDropItem : IDisposable
{
    protected WebDropItem(string name) => Name = WebFileNames.Sanitize(name);

    /// <summary>
    /// The name it will most likely be saved under; its extension decides the donut's slices. The saved file may
    /// still get another extension when its bytes say it is something else.
    /// </summary>
    public string Name { get; }

    /// <summary>True when the drag gave only an address for it, so it can't be saved (<see cref="FromLink"/>).</summary>
    public virtual bool IsLink => false;

    /// <summary>Its length in bytes when the drag says it.</summary>
    public virtual long? Size => null;

    /// <summary>Writes the file into <paramref name="folder"/> and returns its path.</summary>
    public abstract Task<string> SaveAsync(string folder, WebFileSaver saver, IProgress<TransferProgress>? progress,
        CancellationToken cancellationToken);

    public virtual void Dispose() => GC.SuppressFinalize(this);

    /// <summary>Bytes the browser hands over (a picture's file, a data: address).</summary>
    public static WebDropItem FromBytes(string name, byte[] bytes, string? mime = null) =>
        new StreamItem(name, _ => Task.FromResult<Stream>(new MemoryStream(bytes, writable: false)), bytes.Length, mime, null);

    /// <summary>A standalone SVG selection, checked for unresolved resources when its job runs.</summary>
    public static WebDropItem FromInlineSvg(byte[] svg) =>
        new StreamItem("image.svg", _ =>
        {
            InlineSvg.EnsureSelfContained(svg);
            return Task.FromResult<Stream>(new MemoryStream(svg, writable: false));
        }, svg.Length, "image/svg+xml", null);

    /// <summary>
    /// A file whose bytes the source app streams on request (a Windows virtual file). <paramref name="owner"/> is
    /// disposed with the item, telling the source the transfer is over.
    /// </summary>
    public static WebDropItem FromStream(string name, Func<CancellationToken, Task<Stream>> open, long? size = null,
        IDisposable? owner = null) =>
        new StreamItem(name, open, size, null, owner);

    /// <summary>A file the browser wrote somewhere temporary (Firefox): copied, the browser's copy left alone.</summary>
    public static WebDropItem FromTemporaryFile(string path) =>
        new StreamItem(Path.GetFileName(path),
            _ => Task.FromResult<Stream>(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16, useAsync: true)),
            SizeOf(path), null, null);

    private static long? SizeOf(string path)
    {
        try
        {
            return new FileInfo(path).Length;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    /// A file the drag gave only an address for. It stands in the donut like the others, but saving it is refused with
    /// <c>error.web_links_off</c>, which says to save the file from the browser first: TsuFiles downloads nothing.
    /// </summary>
    public static WebDropItem FromLink(string name) => new LinkItem(name);

    private sealed class StreamItem(string name, Func<CancellationToken, Task<Stream>> open, long? size, string? mime, IDisposable? owner)
        : WebDropItem(name)
    {
        public override long? Size => size;

        public override async Task<string> SaveAsync(string folder, WebFileSaver saver, IProgress<TransferProgress>? progress,
            CancellationToken cancellationToken)
        {
            await using var stream = await open(cancellationToken);
            return await saver.SaveAsync(stream, folder, Name, mime, size, progress, cancellationToken);
        }

        public override void Dispose()
        {
            owner?.Dispose();
            base.Dispose();
        }
    }

    private sealed class LinkItem(string name) : WebDropItem(name)
    {
        public override bool IsLink => true;

        public override Task<string> SaveAsync(string folder, WebFileSaver saver, IProgress<TransferProgress>? progress,
            CancellationToken cancellationToken) =>
            Task.FromException<string>(new ConversionRefusedException("error.web_links_off"));
    }
}

/// <summary>
/// The files of one browser drag, each standing in the donut and the job as a path that doesn't exist yet (a
/// placeholder in <see cref="WorkFolder"/>, named like the file will be) until its conversion saves it.
/// </summary>
public sealed class WebDrop : IDisposable
{
    private readonly Dictionary<string, WebDropItem> _items = new(StringComparer.Ordinal);
    private readonly List<string> _placeholders = [];
    private int _disposed;

    /// <param name="items">What the drag brought.</param>
    /// <param name="workRoot">Folder for TsuFiles's own copies (<see cref="DefaultWorkRoot"/>).</param>
    public WebDrop(IReadOnlyList<WebDropItem> items, string workRoot)
    {
        WorkFolder = Path.Combine(workRoot, Guid.NewGuid().ToString("N")[..10]);
        for (var i = 0; i < items.Count; i++)
        {
            // A folder per item: two pictures called "image.jpg" stay two files.
            var placeholder = Path.Combine(WorkFolder, "drop", (i + 1).ToString(), items[i].Name);
            _items[placeholder] = items[i];
            _placeholders.Add(placeholder);
        }
    }

    /// <summary>
    /// %TEMP%\TsuFiles\web (~/.cache/tsufiles/web on Linux, in <see cref="WorkFolders.Root"/>): originals that aren't kept
    /// are saved here and deleted after their conversion.
    /// </summary>
    public static string DefaultWorkRoot => Path.Combine(WorkFolders.Root, "web");

    /// <summary>This drop's own folder inside the work root.</summary>
    public string WorkFolder { get; }

    /// <summary>
    /// Whether only the converted file is kept, whatever Settings says (<see cref="WebDropOptions.SaveOnlyConverted"/>);
    /// null follows Settings. A picture from the clipboard keeps only its result: the original was never a file.
    /// </summary>
    public bool? SaveOnlyConverted { get; init; }

    /// <summary>The paths the files stand as until they are saved.</summary>
    public IReadOnlyList<string> Placeholders => _placeholders;

    /// <summary>True for a placeholder of any drop (a path in the <see cref="DefaultWorkRoot"/>'s drop folders).</summary>
    public static bool IsPlaceholder(string path)
    {
        try
        {
            var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(DefaultWorkRoot)) + Path.DirectorySeparatorChar;
            var full = Path.GetFullPath(path);
            return full.StartsWith(root, StringComparison.OrdinalIgnoreCase)
                   && full[root.Length..].Split(Path.DirectorySeparatorChar) is [_, "drop", _, _];
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }

    /// <summary>True for a path of this drop that isn't a file yet.</summary>
    public bool Holds(string path) => _items.ContainsKey(path);

    internal WebDropItem ItemFor(string placeholder) =>
        _items.TryGetValue(placeholder, out var item) ? item : throw new ArgumentException("Not a file of this drop.", nameof(placeholder));

    /// <summary>The fetcher that saves this drop's files when a conversion runs.</summary>
    public WebDropFetcher CreateFetcher(WebDropOptions options, WebFileSaver saver) => new(this, options, saver);

    /// <summary>Ends the transfers the items still hold open (the source app may wait for that).</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;
        foreach (var item in _items.Values)
        {
            try
            {
                item.Dispose();
            }
            catch (Exception ex) when (ex is IOException or InvalidOperationException or System.Runtime.InteropServices.COMException)
            {
                // The source app went away: nothing left to end.
            }
        }
    }

    /// <summary>
    /// Deletes work folders older than <paramref name="age"/> that a crash or a power cut left behind. A folder still in
    /// use is skipped.
    /// </summary>
    public static void DeleteStale(string workRoot, TimeSpan age)
    {
        try
        {
            if (!Directory.Exists(workRoot))
                return;
            foreach (var folder in Directory.EnumerateDirectories(workRoot))
            {
                if (DateTime.UtcNow - Directory.GetLastWriteTimeUtc(folder) > age)
                    TryDeleteFolder(folder);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    internal static void TryDeleteFolder(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
        catch (IOException) { /* a viewer still holds a file; the stale sweep deletes it later */ }
        catch (UnauthorizedAccessException) { }
    }
}

/// <summary>Where files dragged from a browser are saved (Settings → General).</summary>
/// <param name="Folder">The download folder; "next to the source" means this folder for these files.</param>
/// <param name="SaveOnlyConverted">The original goes into the work folder and is deleted after the conversion.</param>
public sealed record WebDropOptions(string Folder, bool SaveOnlyConverted);

/// <summary>Saves a <see cref="WebDrop"/>'s files for the job that converts them, and cleans up after it.</summary>
public sealed class WebDropFetcher(WebDrop drop, WebDropOptions options, WebFileSaver saver) : ISourceFetcher
{
    public WebDropOptions Options => options;

    /// <summary>
    /// <paramref name="preset"/> with "next to the source" pointing at the download folder, also when the original is
    /// only kept in the work folder.
    /// </summary>
    public Preset Apply(Preset preset)
    {
        var copy = preset.Clone();
        copy.Output.SourceFolder = options.Folder;
        return copy;
    }

    /// <summary>Folder the originals are saved in.</summary>
    public string SaveFolder => options.SaveOnlyConverted ? Path.Combine(drop.WorkFolder, "files") : options.Folder;

    public bool Fetches(string path) => drop.Holds(path);

    public Task<string> FetchAsync(string placeholder, IProgress<TransferProgress> progress, CancellationToken cancellationToken) =>
        drop.ItemFor(placeholder).SaveAsync(SaveFolder, saver, progress, cancellationToken);

    public void Release(ConversionJob job)
    {
        drop.Dispose();
        // Holds the originals of "Save only the converted file"; otherwise it was never created.
        WebDrop.TryDeleteFolder(drop.WorkFolder);
    }
}
