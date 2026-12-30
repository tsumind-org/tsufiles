// THE place where conversion engines are registered. Adding an engine = one line in CreateAll.

using Microsoft.Extensions.Logging;
using TsuFiles.Core.Conversion;
using TsuFiles.Engines.Hwp;
using TsuFiles.Engines.Hwp.Hwpx;
using TsuFiles.Engines.Infrastructure;
using TsuFiles.Engines.Ocr;
using TsuFiles.Engines.Office;
using TsuFiles.Engines.Pdf;

namespace TsuFiles.Engines;

/// <summary>Creates every built-in converter.</summary>
public static class EngineRegistry
{
    /// <summary>
    /// Instantiates all converters. The order breaks ties between routes that cost the same (ConverterCatalog ranks
    /// the first five, the rest are equal), so moving a line can change which engine converts a file. Software installed on the
    /// system is not used, except Microsoft Office on Windows (MicrosoftOfficeConverter, phiếu TG1): a system-wide
    /// LibreOffice or tools on PATH are never used.
    /// </summary>
    /// <param name="loggers">
    /// The app's log; LibreOffice writes when a file needed its container repacked.
    /// </param>
    public static IReadOnlyList<IConverter> CreateAll(EngineEnvironment env, ILoggerFactory? loggers = null) =>
    [
        new PdfSharpConverter(),
        new RhwpConverter(),
        new SpreadsheetConverter(),
        new DocxWriterConverter(),
        new LibreOfficeConverter(env, loggers?.CreateLogger<LibreOfficeConverter>()),
        new PdfTablesConverter(),
        new TesseractConverter(),
        new MicrosoftOfficeConverter(),
    ];

    /// <summary>Finds the PDF merger among the converters.</summary>
    public static IPdfMerger? FindPdfMerger(IEnumerable<IConverter> converters) =>
        converters.OfType<IPdfMerger>().FirstOrDefault();
}
