// The visible part of digital signatures on a scanned page, kept out of its text recognition (TesseractConverter).
//
// A signed administrative scan carries, at the paper's edge, a signature field with a logo and three or four lines of
// 5 pt print ("Người ký", "Cơ quan", "Thời gian ký"). Drawn into the picture Tesseract reads, they came out twice and as
// letters of no word, and the row they made joined the table of the page's heading, whose columns then no longer fitted
// ("Số: 49/2026/NQ-CP" on two lines). The page is read without them, and they go onto the recognized page as what they
// are: annotations with an appearance, which a document shows as a picture in its place (PdfDocumentReader.Annotations).

using PdfSharp.Pdf;
using PdfSharp.Pdf.Advanced;

namespace TsuFiles.Engines.Ocr;

/// <summary>The appearances of the signature fields of a scanned page.</summary>
internal static class SignatureLooks
{
    private const int Hidden = 2, NoView = 32;

    /// <summary>
    /// True when all that page <paramref name="index"/> of <paramref name="document"/> may show besides its content is
    /// digital signatures whose looks can be copied: read without its annotations it loses nothing else. A ticked box, a
    /// filled field (with or without an appearance: PDFium makes one) or a stamp beside them makes it false. A turned or
    /// cropped page is read as it looks, since its annotations are placed on the sheet before that.
    /// </summary>
    public static bool Only(PdfDocument document, int index)
    {
        try
        {
            var page = document.Pages[index];
            var sheet = page.MediaBox;
            var crop = page.CropBox;
            if (page.Elements.GetInteger("/Rotate") % 360 != 0 || sheet.X1 != 0 || sheet.Y1 != 0
                || !crop.IsZero && (crop.X1 != 0 || crop.Y1 != 0 || crop.X2 != sheet.X2 || crop.Y2 != sheet.Y2))
                return false;
            var shown = Annotations(page).Where(IsShown).ToList();
            // A signature without an appearance shows nothing.
            return shown.Any(HasLook) && shown.All(a => IsSignature(a) && (HasLook(a) || a.Elements["/AP"] is null));
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or NullReferenceException or InvalidCastException)
        {
            return false; // a broken page or annotation dictionary: the page is read as it looks
        }
    }

    /// <summary>
    /// Puts the looks of the signatures of <paramref name="from"/> on <paramref name="page"/> of the same document, as
    /// stamps: the page is a new one, which nobody signed.
    /// </summary>
    public static void Copy(PdfPage from, PdfPage page)
    {
        var kept = new PdfArray(page.Owner);
        foreach (var annotation in Annotations(from).Where(a => IsShown(a) && HasLook(a) && IsSignature(a)))
        {
            var look = new PdfDictionary(page.Owner);
            look.Elements["/N"] = annotation.Elements.GetDictionary("/AP")!.Elements["/N"];
            var stamp = new PdfDictionary(page.Owner);
            stamp.Elements.SetName("/Type", "/Annot");
            stamp.Elements.SetName("/Subtype", "/Stamp");
            stamp.Elements["/Rect"] = annotation.Elements["/Rect"];
            stamp.Elements["/AP"] = look;
            stamp.Elements.SetInteger("/F", 4); // printed too
            page.Owner.Internals.AddObject(stamp);
            kept.Elements.Add(stamp.Reference!);
        }
        page.Elements["/Annots"] = kept;
    }

    private static IEnumerable<PdfDictionary> Annotations(PdfPage page) =>
        page.Elements.GetArray("/Annots") is { } list
            ? list.Elements.Select(item => item is PdfReference reference ? reference.Value : item).OfType<PdfDictionary>()
            : [];

    /// <summary>The annotation may draw something on the page (links and pop-ups do not).</summary>
    private static bool IsShown(PdfDictionary annotation) =>
        annotation.Elements.GetName("/Subtype") is not ("/Link" or "/Popup")
        && (annotation.Elements.GetInteger("/F") & (Hidden | NoView)) == 0;

    /// <summary>The annotation has one normal appearance, which can be put on another page.</summary>
    private static bool HasLook(PdfDictionary annotation) =>
        annotation.Elements["/Rect"] is not null
        && annotation.Elements.GetDictionary("/AP")?.Elements["/N"] is PdfReference;

    /// <summary>A signature field, its type given by itself or by the field it belongs to.</summary>
    private static bool IsSignature(PdfDictionary annotation)
    {
        var field = annotation;
        for (var depth = 0; field is not null && depth < 8; depth++)
        {
            if (field.Elements.GetName("/FT") is { Length: > 0 } type)
                return type == "/Sig";
            field = field.Elements.GetDictionary("/Parent");
        }
        return false;
    }
}
