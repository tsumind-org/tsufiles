// XLS → XLSX without Excel or LibreOffice (XLS is read, not written).
// XLSX / XLS → PDF goes through the document model (sheets become tables, SheetDocument) and the
// built-in PDF renderer (RhwpConverter).

using TsuFiles.Core.Conversion;
using TsuFiles.Engines.Infrastructure;
using TsuFiles.Engines.Office.Sheets;

namespace TsuFiles.Engines.Office;

/// <summary>Converts between spreadsheet formats in-process.</summary>
public sealed class SpreadsheetConverter : IConverter
{
    public string Id => "spreadsheet";
    public string DisplayName => "Spreadsheets (built-in)";
    public int MaxParallelism => 0;

    public IReadOnlyList<ConversionEdge> Edges { get; } = [new("xls", "xlsx")];

    public EngineStatus GetStatus() =>
        EngineStatus.Available("XLS → XLSX",
            $"{EngineVersions.BuiltIn} · {EngineVersions.Library("ExcelDataReader", typeof(ExcelDataReader.ExcelReaderFactory))}");

    public Task<IReadOnlyList<string>> ConvertAsync(ConversionStep step, IProgress<double>? progress, CancellationToken cancellationToken) =>
        Task.Run<IReadOnlyList<string>>(() =>
        {
            progress?.Report(0.1);
            var book = XlsReader.Read(step.InputPath);
            cancellationToken.ThrowIfCancellationRequested();
            progress?.Report(0.6);

            var outputs = Write(book, step);
            progress?.Report(1);
            return outputs;
        }, cancellationToken);

    /// <summary>Writes a workbook as the step's XLSX (also PdfTablesConverter's output).</summary>
    internal static IReadOnlyList<string> Write(Workbook book, ConversionStep step)
    {
        if (step.Output.Allocate("xlsx") is not { } path)
            return [];
        XlsxWriter.Write(book, path);
        return [path];
    }
}
