// Anything → DOCX without Word, LibreOffice or Pandoc: a built-in reader (DocumentReaders) turns the source into the
// document model and DocxWriter writes WordprocessingML. Its edges cost less than Pandoc's and LibreOffice's, so the
// built-in writer is used wherever it can read the source.

using TsuFiles.Core.Conversion;
using TsuFiles.Core.Presets;
using TsuFiles.Engines.Hwp.Hwpx;
using TsuFiles.Engines.Hwp.Hwpx.Docx;
using TsuFiles.Engines.Infrastructure;

namespace TsuFiles.Engines.Office;

/// <summary>Writes DOCX files with the built-in WordprocessingML writer.</summary>
public sealed class DocxWriterConverter : IConverter
{
    /// <summary>Below Pandoc's and LibreOffice's direct edges (10 and more), so the built-in writer wins.</summary>
    private const int Cost = 8;

    public string Id => "docx-writer";
    public string DisplayName => "DOCX writer (built-in)";
    public int MaxParallelism => 0;

    public IReadOnlyList<ConversionEdge> Edges { get; } = [new("pdf", "docx", Cost)];

    public EngineStatus GetStatus() => EngineStatus.Available("PDF → DOCX", EngineVersions.BuiltIn);

    public async Task<IReadOnlyList<string>> ConvertAsync(ConversionStep step, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        progress?.Report(0.1);
        var document = await DocumentReaders.ReadAsync(step.InputPath, step.From, step.WorkDirectory, cancellationToken,
            ocrLayer: step.Preset.Pdf.Ocr, exactLayout: step.Preset.Pdf.WordLayout == PdfWordLayout.Exact);
        progress?.Report(0.6);

        var output = step.Output.Allocate("docx");
        if (output is null)
            return [];
        await Task.Run(() => DocxWriter.Write(document, output), cancellationToken);
        progress?.Report(1);
        return [output];
    }
}
