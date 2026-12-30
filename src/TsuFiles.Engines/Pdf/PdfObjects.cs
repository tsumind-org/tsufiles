// Small helpers for reading PDFsharp's object tree.

using PdfSharp.Pdf;
using PdfSharp.Pdf.Advanced;

namespace TsuFiles.Engines.Pdf;

internal static class PdfObjects
{
    /// <summary>The object a reference points to; a name stored as an object of its own (ImageMagick does) as a name.</summary>
    internal static PdfItem? Resolve(PdfItem? item) => item is PdfReference reference
        ? reference.Value is PdfNameObject name ? new PdfName(name.Value) : reference.Value
        : item;
}
