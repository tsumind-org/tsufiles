// Decides what in a drag from a web browser is a file to convert. The rules, in order:
//
//   1. Files the browser hands over itself (the picture's own bytes as a Windows virtual file, Firefox's temporary
//      copy): taken as they are. Internet shortcuts (".url", what any dragged link also comes with) and programs are
//      not taken.
//   2. The picture itself when the drag carries it another way: a data: address, or its pixels (as PNG). A download the
//      page offers (4) still comes first: the pixels may only be its icon.
//   3. A picture that only has an address (the dragged HTML fragment is one <img> and no text; a Firefox file promise).
//   4. A download a page offers (DownloadURL): named as the page says.
//   5. Links: only when the address ends in an extension TsuFiles converts (".pdf", ".docx", ".png"), never a web page
//      (".html", ".php", no extension).
//
// TsuFiles downloads nothing: what only has an address (3 to 5) is offered under its name and refused when it is to be
// saved, with the advice to save it from the browser first (WebDropItem.FromLink).
//
// A complete standalone SVG text selection is a picture too. Other plain text is not a file.

using TsuFiles.Core.Formats;

namespace TsuFiles.Core.Web;

/// <summary>The parts of a drag TsuFiles reads for files from a browser.</summary>
public sealed class BrowserDragContent
{
    /// <summary>Files the drag hands over with their bytes (virtual files, a browser's temporary copy).</summary>
    public IReadOnlyList<WebDropItem> Files { get; init; } = [];

    /// <summary>Text of the address formats, by format name (<see cref="BrowserDragFormats"/>).</summary>
    public IReadOnlyDictionary<string, string> Texts { get; init; } = new Dictionary<string, string>();

    /// <summary>The picture's pixels from the drag itself, made into a file on request; null when there are none.</summary>
    public Func<WebDropItem?>? Picture { get; init; }

    /// <summary>True when the drag names a web address in a link format: it comes from a browser.</summary>
    public bool HasAddress => AddressFormatNames.Any(f => Texts.TryGetValue(f, out var text) && !string.IsNullOrWhiteSpace(text));

    /// <summary>The formats that carry a web address (by native name).</summary>
    public static IReadOnlyList<string> AddressFormatNames { get; } =
    [
        BrowserDragFormats.DownloadUrlFormat, BrowserDragFormats.MozFilePromiseUrl, BrowserDragFormats.MozUrl,
        BrowserDragFormats.UniformResourceLocatorW, BrowserDragFormats.UniformResourceLocator, BrowserDragFormats.NetscapeUrl,
        BrowserDragFormats.MacUrl, BrowserDragFormats.UriList,
    ];

    public string? Text(string format) =>
        Texts.TryGetValue(format, out var text) && !string.IsNullOrWhiteSpace(text) ? text : null;
}

public static class BrowserDrag
{
    /// <summary>
    /// The files in <paramref name="content"/>, in the order they were dragged; empty when it holds none (a page link,
    /// a text selection). Files of <see cref="BrowserDragContent.Files"/> not returned are disposed.
    /// </summary>
    public static IReadOnlyList<WebDropItem> Files(BrowserDragContent content)
    {
        var handed = new List<WebDropItem>();
        foreach (var file in content.Files)
        {
            if (WebFileNames.IsBlocked(file.Name))
                file.Dispose();
            else
                handed.Add(file);
        }
        if (handed.Count > 0)
            return handed;

        if (InlineSvg.Read(content.Text(BrowserDragFormats.PlainText)) is { } svg)
            return [WebDropItem.FromInlineSvg(svg)];

        var html = content.Text(BrowserDragFormats.Html) ?? content.Text(BrowserDragFormats.WindowsHtml) ?? content.Text(BrowserDragFormats.MacHtml);
        if (BrowserDragFormats.ImageOnly(html) is { } src && Address(src, image: true, Base(content)) is { } image)
            return [image.IsLink ? Pixels(content) ?? image : image];

        if (content.Text(BrowserDragFormats.MozFilePromiseUrl) is { } promised
            && Address(promised.Trim(), image: true, null, content.Text(BrowserDragFormats.MozFilePromiseName)?.Trim()) is { } promise)
            return [promise.IsLink ? Pixels(content) ?? promise : promise];

        if (BrowserDragFormats.ParseDownloadUrl(content.Text(BrowserDragFormats.DownloadUrlFormat)) is { } download
            && Address(download.Url.OriginalString, image: false, null, download.Name, download.Mime) is { } offered)
            return [offered];

        // A picture with its pixels: better than an address nothing is downloaded from.
        if (Pixels(content) is { } pixels)
            return [pixels];

        var items = new List<WebDropItem>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var url in Links(content))
        {
            if (seen.Add(url) && Address(url, image: false, null) is { } item)
                items.Add(item);
        }
        return items;
    }

    /// <summary>The picture's pixels as a file; null without them, or without an address (not from a browser).</summary>
    private static WebDropItem? Pixels(BrowserDragContent content) => content.HasAddress ? content.Picture?.Invoke() : null;

    /// <summary>The addresses of the link formats, the most precise first.</summary>
    private static IEnumerable<string> Links(BrowserDragContent content)
    {
        foreach (var url in BrowserDragFormats.ParseMozUrl(content.Text(BrowserDragFormats.MozUrl)))
            yield return url;
        foreach (var format in new[] { BrowserDragFormats.UniformResourceLocatorW, BrowserDragFormats.UniformResourceLocator, BrowserDragFormats.MacUrl })
        {
            if (content.Text(format) is { } text)
                yield return text.Trim();
        }
        foreach (var url in BrowserDragFormats.ParseMozUrl(content.Text(BrowserDragFormats.NetscapeUrl)))
            yield return url;
        foreach (var url in BrowserDragFormats.ParseUriList(content.Text(BrowserDragFormats.UriList)))
            yield return url;
    }

    /// <summary>The page address, for a picture whose src is relative.</summary>
    private static Uri? Base(BrowserDragContent content) =>
        Links(content).Select(u => Uri.TryCreate(u, UriKind.Absolute, out var uri) ? uri : null).FirstOrDefault(u => u is not null);

    /// <summary>
    /// The file at <paramref name="address"/>, or null when it isn't one TsuFiles takes: not http(s) or data:, a web
    /// page, a program, or a link whose type can't be told from its name.
    /// </summary>
    /// <param name="image">The address is a picture's: taken even without an extension (".jpg" stands in).</param>
    internal static WebDropItem? Address(string address, bool image, Uri? pageAddress, string? name = null, string? mime = null)
    {
        if (address.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
        {
            if (BrowserDragFormats.DecodeDataUrl(address) is not { } data
                || WebFormats.ExtensionForMime(data.Mime) is not { } dataExtension
                || FormatRegistry.FindByExtension(dataExtension) is null)
                return null;
            return WebDropItem.FromBytes(WebFileNames.WithExtension(name ?? "image", dataExtension), data.Bytes, data.Mime);
        }

        // "/img/a.png" and "//cdn/a.png" are relative to the page (on Unix .NET would take the first for a file path).
        Uri? url = null;
        if (address.Contains("://", StringComparison.Ordinal))
            Uri.TryCreate(address, UriKind.Absolute, out url);
        else if (pageAddress is not null)
            Uri.TryCreate(pageAddress, address, out url);
        if (url is null || (url.Scheme != Uri.UriSchemeHttps && url.Scheme != Uri.UriSchemeHttp))
            return null;

        var fileName = WebFileNames.Sanitize(name ?? WebFileNames.FromUrl(url), image ? "image" : "download");
        if (WebFileNames.IsBlocked(fileName))
            return null;
        if (WebFileNames.IsPage(fileName))
        {
            if (!image)
                return null;
            fileName = FormatRegistry.NameWithoutExtension(fileName);
        }
        if (FormatRegistry.Detect(fileName) is not null)
            return WebDropItem.FromLink(fileName);
        if (image || WebFormats.IsImage(mime))
            return WebDropItem.FromLink(WebFileNames.WithExtension(fileName, WebFormats.ExtensionForMime(mime) ?? "jpg"));
        if (WebFormats.ExtensionForMime(mime) is { } extension && FormatRegistry.FindByExtension(extension) is not null)
            return WebDropItem.FromLink(WebFileNames.WithExtension(fileName, extension));
        return null;
    }
}
