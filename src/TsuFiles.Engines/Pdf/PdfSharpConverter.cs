// Builds PDFs from images and merges PDFs (PDFsharp, MIT). It also opens PDFs for the other PDF code: damaged files
// get one mended try (PdfRepair), locked ones the message about the password.

using System.Runtime.ExceptionServices;
using ImageMagick;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;
using TsuFiles.Core.Conversion;
using TsuFiles.Core.Presets;
using TsuFiles.Engines.Infrastructure;
using TsuFiles.Engines.Magick;

namespace TsuFiles.Engines.Pdf;

/// <summary>Image → PDF, PDF → PDF (a checked copy) and PDF merging.</summary>
public sealed class PdfSharpConverter : IConverter, IPdfMerger
{
    private const double PointsPerInch = 72.0;

    public string Id => "pdfsharp";
    public string DisplayName => "PDFsharp";
    public int MaxParallelism => 0;

    public IReadOnlyList<ConversionEdge> Edges { get; } =
    [
        .. ImageReader.Formats.Select(source => new ConversionEdge(source, "pdf")),
        new("pdf", "pdf"),
    ];

    public EngineStatus GetStatus() => EngineStatus.Available(version: EngineVersions.Library("PDFsharp", typeof(PdfDocument)));

    public Task<IReadOnlyList<string>> ConvertAsync(ConversionStep step, IProgress<double>? progress, CancellationToken cancellationToken) =>
        Task.Run(() => step.From == "pdf" ? Copy(step, progress, cancellationToken) : ImageToPdf(step, progress, cancellationToken), cancellationToken);

    public Task MergeAsync(IReadOnlyList<string> inputPaths, string outputPath, CancellationToken cancellationToken) =>
        Task.Run(() => Merge(inputPaths, outputPath, cancellationToken), cancellationToken);

    internal static void Merge(IReadOnlyList<string> inputs, string outputPath, CancellationToken ct, PdfMergeStructure.Limits? limits = null)
    {
        using var output = new PdfDocument();
        var structure = new PdfMergeStructure(output, limits ?? new());
        foreach (var input in inputs)
        {
            ct.ThrowIfCancellationRequested();
            using var source = Open(input, PdfDocumentOpenMode.Import, ct);
            var pages = new Dictionary<PdfObjectID, PdfPage>();
            foreach (var page in source.Pages)
                pages[page.Reference!.ObjectID] = output.AddPage(page);
            structure.Carry(source, pages, ct);
        }
        structure.Write(ct);
        output.Save(outputPath);
    }

    /// <summary>Places every frame of an image (TIFF pages, ...) on a PDF page of its own size.</summary>
    private static IReadOnlyList<string> ImageToPdf(ConversionStep step, IProgress<double>? progress, CancellationToken ct)
    {
        var options = step.Preset.Image;
        using var frames = ImageReader.Read(step.InputPath, step.From);

        using var document = new PdfDocument();
        for (var i = 0; i < frames.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            var frame = frames[i];
            var dpi = frame.Density.Units == DensityUnit.PixelsPerInch && frame.Density.X > 0 ? frame.Density.X
                : frame.Density.Units == DensityUnit.PixelsPerCentimeter && frame.Density.X > 0 ? frame.Density.X * 2.54
                : 96.0;

            ImageReader.Upright(frame);

            var imageWidthPt = frame.Width / dpi * PointsPerInch;
            var imageHeightPt = frame.Height / dpi * PointsPerInch;
            var page = document.AddPage();
            page.Width = XUnit.FromPoint(imageWidthPt);
            page.Height = XUnit.FromPoint(imageHeightPt);

            var box = new XRect(0, 0, imageWidthPt, imageHeightPt);
            if (CmykPictures.Keeps(frame))
            {
                // Print work keeps its colours: CMYK (and its profile) in the PDF too (#1027).
                CmykPictures.Place(document, page, frame, asJpeg: step.From == "jpg", JpegQuality(options), box);
            }
            else
            {
                using var stream = EncodeForPdf(frame, step.From, options);
                using var ximage = XImage.FromStream(stream);
                using var gfx = XGraphics.FromPdfPage(page);
                gfx.DrawImage(ximage, box);
            }

            progress?.Report((i + 1.0) / frames.Count);
        }

        var path = step.Output.Allocate("pdf");
        if (path is null)
            return [];
        document.Save(path);
        return [path];
    }

    /// <summary>
    /// PDF → PDF: the file as it is, with its bookmarks, links and form fields. It is opened first, so a damaged or
    /// locked file fails instead of being copied.
    /// </summary>
    private static IReadOnlyList<string> Copy(ConversionStep step, IProgress<double>? progress, CancellationToken ct)
    {
        using (Open(step.InputPath, PdfDocumentOpenMode.Import, ct))
        {
        }
        ct.ThrowIfCancellationRequested();
        var output = step.Output.Allocate("pdf");
        if (output is null)
            return [];
        CopyWritable(step.InputPath, output);
        progress?.Report(1);
        return [output];
    }

    /// <summary>
    /// Opens a PDF to change it. One locked only against changes (it opens without a password) has its pages copied
    /// into a new PDF instead: bookmarks and form fields stay behind then.
    /// </summary>
    internal static PdfDocument OpenForChanges(string path, CancellationToken cancellationToken = default)
    {
        try
        {
            return OpenTolerant(path, PdfDocumentOpenMode.Modify, cancellationToken);
        }
        catch (PdfReaderException ex) when (ex.Message.Contains("owner password", StringComparison.OrdinalIgnoreCase))
        {
            using var source = Open(path, PdfDocumentOpenMode.Import, cancellationToken);
            var copy = new PdfDocument();
            foreach (var page in source.Pages)
                copy.AddPage(page);
            return copy;
        }
        catch (PdfReaderException ex) when (ex.Message.Contains("password", StringComparison.OrdinalIgnoreCase))
        {
            throw PdfDocumentReader.PasswordProtected();
        }
    }

    /// <summary>Copies a PDF without passing a source's read-only attribute to the generated output.</summary>
    internal static void CopyWritable(string source, string destination)
    {
        File.Copy(source, destination, overwrite: true);
        File.SetAttributes(destination, File.GetAttributes(destination) & ~FileAttributes.ReadOnly);
    }

    /// <summary>
    /// Opens a PDF. A file PDFsharp reads is opened as it is; one it refuses gets one mended try (<see cref="PdfRepair"/>,
    /// issue #1175), and when that does not help either the original error is thrown. The file on disk is never changed.
    /// </summary>
    private static PdfDocument OpenTolerant(string path, PdfDocumentOpenMode mode, CancellationToken cancellationToken)
    {
        try
        {
            return PdfSharpGuard.Open(path, mode, cancellationToken);
        }
        catch (Exception ex) when (ex is not (OperationCanceledException or PdfTooDeepException)
            && !ex.Message.Contains("password", StringComparison.OrdinalIgnoreCase))
        {
            if (PdfRepair.RepairFile(path, cancellationToken) is not { } repaired)
                throw;
            try
            {
                return PdfSharpGuard.Open(repaired, mode, cancellationToken);
            }
            catch (Exception second) when (second is not (OperationCanceledException or PdfTooDeepException))
            {
                ExceptionDispatchInfo.Capture(ex).Throw(); // the original message is the useful one
                throw;
            }
        }
    }

    /// <summary>Opens a PDF; a password-protected one fails with the message the other PDF conversions give.</summary>
    internal static PdfDocument Open(string path, PdfDocumentOpenMode mode, CancellationToken cancellationToken = default)
    {
        try
        {
            return OpenTolerant(path, mode, cancellationToken);
        }
        catch (PdfReaderException ex) when (ex.Message.Contains("password", StringComparison.OrdinalIgnoreCase))
        {
            throw PdfDocumentReader.PasswordProtected();
        }
    }

    /// <summary>
    /// Encodes a frame for embedding. JPEG sources stay JPEG (no generational loss beyond one re-encode at high quality);
    /// everything else is embedded losslessly as PNG.
    /// </summary>
    private static MemoryStream EncodeForPdf(IMagickImage<byte> frame, string sourceFormat, ImageOptions options)
    {
        // PDFsharp takes grey and RGB pictures; CMYK ones are placed by CmykPictures, this is only a safety net (#1055).
        PdfPictures.ToRgb(frame);
        var stream = new MemoryStream();
        if (sourceFormat == "jpg" && !frame.HasAlpha)
        {
            frame.Quality = JpegQuality(options);
            frame.Write(stream, MagickFormat.Jpeg);
        }
        else
        {
            PdfPictures.WritePng(frame, stream);
        }
        stream.Position = 0;
        return stream;
    }

    /// <summary>A JPEG source goes into the PDF as JPEG again, at the preset's quality but never below 85.</summary>
    private static uint JpegQuality(ImageOptions options) => (uint)Math.Clamp(Math.Max(options.Quality, 85), 1, 100);
}
