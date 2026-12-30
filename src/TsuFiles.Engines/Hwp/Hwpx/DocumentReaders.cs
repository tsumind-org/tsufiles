// The one place that knows how to read a file of some format into the document model (HDocument). The built-in PDF
// renderer (RhwpConverter: the model through the HWPX writer and rhwp) and the DOCX writer (DocxWriterConverter) take
// their input formats from here, so a new reader is one line in BuiltIn and both (and every route through them) pick
// it up.

using TsuFiles.Engines.Hwp.Hwpx.Docx;
using TsuFiles.Engines.Office.Sheets;
using TsuFiles.Engines.Pdf;

namespace TsuFiles.Engines.Hwp.Hwpx;

/// <summary>Registry of document readers: format id → reader.</summary>
internal static class DocumentReaders
{
    /// <summary>Readers built into TsuFiles: (input file, folder for extracted pictures) → document.</summary>
    private static readonly Dictionary<string, Func<string, string, HDocument>> BuiltIn = new(StringComparer.OrdinalIgnoreCase)
    {
        ["docx"] = DocxReader.Read,
        ["xlsx"] = (path, _) => SheetDocument.Build(XlsxReader.Read(path)),
        ["xls"] = (path, _) => SheetDocument.Build(XlsReader.Read(path)),
        ["pdf"] = PdfDocumentReader.ReadLayout,
    };

    /// <summary>Formats read without any optional engine.</summary>
    public static IEnumerable<string> BuiltInFormats => BuiltIn.Keys;

    /// <summary>Reads <paramref name="path"/> (of format <paramref name="format"/>) into the document model.</summary>
    /// <param name="workDirectory">Scratch folder of the job: extracted pictures go into a new folder inside it.</param>
    /// <param name="ocrLayer">A PDF's OCR layer is its text (<see cref="PdfDocumentReader.ReadWithOcrLayer"/>).</param>
    /// <param name="exactLayout">A PDF keeps the look of its pages (<see cref="PdfDocumentReader.ReadExact"/>).</param>
    public static async Task<HDocument> ReadAsync(string path, string format, string workDirectory, CancellationToken cancellationToken,
        bool ocrLayer = false, bool exactLayout = false)
    {
        var media = Path.Combine(workDirectory, $"media-{Guid.NewGuid():N}");
        // A scan whose text was recognized becomes an editable document in either layout: paragraphs, tables found from
        // the scan's rules, seals and signatures as pictures (PdfDocumentReader.ScanLayout). Not the exact layout's text
        // boxes on the scan: Word's dark mode showed their text white on the white page, and they edit badly.
        if (ocrLayer && format == "pdf")
            return await Task.Run(() => PdfDocumentReader.ReadWithOcrLayer(path, media, layout: true), cancellationToken);
        if (exactLayout && format == "pdf")
            return await Task.Run(() => PdfDocumentReader.ReadExact(path, media), cancellationToken);
        if (BuiltIn.TryGetValue(format, out var reader))
            return await Task.Run(() => reader(path, media), cancellationToken);
        throw new NotSupportedException($"There is no document reader for {format.ToUpperInvariant()} files.");
    }
}
