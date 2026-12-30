// Pictures of PDF pages for the file previews (PDFium).

using PDFtoImage;
using PDFtoImage.Exceptions;
using SkiaSharp;

#pragma warning disable CA1416 // PDFium ships for every desktop platform TsuFiles targets.

namespace TsuFiles.Engines.Pdf;

public sealed record PdfPagePreview(byte[] Png, int Width, int Height);

/// <summary>
/// One cached PDF snapshot for previews. The bytes and page geometry are read once, so a file with hundreds of
/// pages does not reopen and inspect the whole file for every thumbnail.
/// </summary>
public sealed class PdfPreviewSource
{
    private readonly byte[] _pdf;
    private readonly IReadOnlyList<(double Width, double Height)> _sizes;

    private PdfPreviewSource(string path, byte[] pdf, IReadOnlyList<(double Width, double Height)> sizes)
    {
        Path = path;
        _pdf = pdf;
        _sizes = sizes;
    }

    public string Path { get; }
    public int PageCount => _sizes.Count;

    public static PdfPreviewSource Open(string path)
    {
        var pdf = File.ReadAllBytes(path);
        try
        {
            var sizes = Conversion.GetPageSizes(pdf, null)
                .Select(size => ((double)size.Width, (double)size.Height))
                .ToList();
            return new PdfPreviewSource(path, pdf, sizes);
        }
        catch (PdfPasswordProtectedException)
        {
            throw PdfDocumentReader.PasswordProtected();
        }
    }

    /// <summary>Renders one page, bounded so a poster-sized page cannot make an enormous bitmap.</summary>
    public PdfPagePreview Preview(int pageIndex = 0, int maxDimension = 2560)
    {
        if (pageIndex < 0 || pageIndex >= _sizes.Count)
            throw new ArgumentOutOfRangeException(nameof(pageIndex));
        var size = _sizes[pageIndex];
        var longest = Math.Max(size.Width, size.Height);
        var dpi = longest <= 0 ? 96 : Math.Clamp((int)Math.Floor(maxDimension * 72 / longest), 36, 150);
        var options = new RenderOptions(Dpi: dpi, WithAnnotations: true, WithFormFill: true, BackgroundColor: SKColors.White);
        try
        {
            using var bitmap = Conversion.ToImages(_pdf, [pageIndex], null, options).Single();
            using var encoded = bitmap.Encode(SKEncodedImageFormat.Png, 100);
            return new PdfPagePreview(encoded.ToArray(), bitmap.Width, bitmap.Height);
        }
        catch (PdfPasswordProtectedException)
        {
            throw PdfDocumentReader.PasswordProtected();
        }
    }
}

public static class PdfPageTools
{
    /// <summary>Renders one page, bounded so a poster-sized page cannot make an enormous bitmap.</summary>
    public static PdfPagePreview Preview(string path, int pageIndex = 0, int maxDimension = 2560) =>
        PdfPreviewSource.Open(path).Preview(pageIndex, maxDimension);
}
