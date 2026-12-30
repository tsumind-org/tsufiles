using ImageMagick;
using TsuFiles.Core.Conversion;
using TsuFiles.Core.Formats;
using TsuFiles.Core.Presets;
using TsuFiles.Core.Settings;
using TsuFiles.Engines;
using TsuFiles.Engines.Hwp.Hwpx;
using TsuFiles.Engines.Infrastructure;

namespace TsuFiles.Engines.Tests;

/// <summary>Real engines + a temp folder with generated sample files.</summary>
public sealed class EngineFixture : IDisposable
{
    public EngineFixture()
    {
        Directory.CreateDirectory(Root);
        var env = new EngineEnvironment(Path.Combine(Root, "data"));
        Converters = EngineRegistry.CreateAll(env);
        Catalog = new ConverterCatalog(Converters);
    }

    public string Root { get; } = Path.Combine(Path.GetTempPath(), "tsufiles-engine-tests", Guid.NewGuid().ToString("N")[..8]);
    public IReadOnlyList<IConverter> Converters { get; }
    public ConverterCatalog Catalog { get; }

    /// <summary>Writes a small 한글 document with the built-in HWPX writer (no external engine needed).</summary>
    public Task<string> MakeHwpxAsync(string folder) =>
        WriteHwpxAsync(MakeDocx(folder, "sample.docx", "TsuFiles 한글 문서 테스트", "", "두 번째 문단입니다. 文件转换 Hello"));

    /// <summary>Writes a Word document of plain paragraphs.</summary>
    public static string MakeDocx(string folder, string name, params string[] paragraphs)
    {
        var docx = new DocxBuilder();
        foreach (var text in paragraphs)
            docx.Paragraph(DocxBuilder.P(DocxBuilder.R(text)));
        return docx.Save(Path.Combine(folder, name));
    }

    /// <summary>
    /// The HWPX the built-in PDF renderer (rhwp) draws from <paramref name="source"/>. HWPX is no longer a format users
    /// convert to (phiếu TG1 G3a-2): it is written inside the renderer's work folder, so tests check it here.
    /// </summary>
    public async Task<string> WriteHwpxAsync(string source, Preset? preset = null)
    {
        var format = FormatRegistry.Detect(source)?.Id ?? throw new ArgumentException($"Unknown format: {source}");
        var document = await DocumentReaders.ReadAsync(source, format, NewFolder(), TestContext.Current.CancellationToken,
            ocrLayer: preset?.Pdf.Ocr ?? false);
        var output = Path.Combine(NewFolder(), Path.GetFileNameWithoutExtension(source) + ".hwpx");
        HwpxWriter.Write(document, output);
        return output;
    }

    /// <summary>Creates a fresh sub folder for one test.</summary>
    public string NewFolder()
    {
        var dir = Path.Combine(Root, Guid.NewGuid().ToString("N")[..6]);
        Directory.CreateDirectory(dir);
        return dir;
    }

    /// <summary>Writes a 320×200 gradient image with a transparent corner in the given format.</summary>
    public static string MakeImage(string folder, string name, MagickFormat format, uint width = 320, uint height = 200)
    {
        using var image = new MagickImage("gradient:#7F77DD-#1D9E75", width, height);
        image.Alpha(AlphaAction.Set);
        // Punch a fully transparent 40×40 hole in the top-left corner (RGBA = 0).
        using (var pixels = image.GetPixels())
            pixels.SetArea(0, 0, 40, 40, new byte[40 * 40 * image.ChannelCount]);
        var path = Path.Combine(folder, name);
        image.Write(path, format);
        return path;
    }

    /// <summary>Writes a multi-page TIFF.</summary>
    public static string MakeMultiPageTiff(string folder, int pages)
    {
        using var collection = new MagickImageCollection();
        for (var i = 0; i < pages; i++)
            collection.Add(new MagickImage(i % 2 == 0 ? MagickColors.Coral : MagickColors.Teal, 120, 80));
        var path = Path.Combine(folder, "pages.tiff");
        collection.Write(path, MagickFormat.Tiff);
        return path;
    }

    /// <summary>A page of a PDF drawn by PDFium, to check what a converted file looks like.</summary>
    public static MagickImage DrawPage(string pdf, int page = 0, int dpi = 72)
    {
#pragma warning disable CA1416 // PDFtoImage: every desktop platform the tests run on
        using var bitmap = PDFtoImage.Conversion.ToImage(File.ReadAllBytes(pdf), page, null, new PDFtoImage.RenderOptions(Dpi: dpi));
#pragma warning restore CA1416
        using var png = bitmap.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
        return new MagickImage(png.ToArray());
    }

    /// <summary>Converts and expects the file to fail; returns its error key and detail.</summary>
    public async Task<(string Key, string Detail)> ConvertFailsAsync(string input, string target)
    {
        var job = await ConvertAsync([input], new Preset { TargetFormat = target });
        Assert.Equal(JobState.Failed, job.State);
        var file = job.Files.Single();
        Assert.Empty(file.Outputs);
        return (file.ErrorKey ?? "", file.ErrorDetail ?? "");
    }

    /// <param name="catalog">Other engines than <see cref="Catalog"/>, e.g. one of them set up differently.</param>
    public async Task<ConversionJob> ConvertAsync(IReadOnlyList<string> sources, Preset preset, ConverterCatalog? catalog = null)
    {
        await using var queue = new JobQueue(catalog ?? Catalog, EngineRegistry.FindPdfMerger(Converters));
        var job = new ConversionJob(sources, preset, preset.Name);
        await queue.RunAsync(job);
        return job;
    }

    public void Dispose()
    {
        try { Directory.Delete(Root, true); } catch (IOException) { }
    }
}
