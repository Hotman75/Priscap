using PrinterApp.Documents.Pdf.Native;

namespace PrinterApp.Documents.Pdf;

/// <summary>
/// PDFium leaves form fields to its form filling module, which can neither follow a matrix nor tell what is
/// printed from what is only displayed. Here the fields become plain annotations, in memory only: they are
/// drawn with the others, under the same rules.
/// </summary>
internal static class PdfFormFields
{
    private const string PlainAnnotation = "Stamp";

    /// <summary>Called inside of the lock of the library, once the page is loaded.</summary>
    public static void MakeDrawable(PdfiumPageHandle page)
    {
        var appearancesReady = false;
        for (var i = 0; i < Pdfium.GetAnnotationCount(page); i++)
        {
            var annotation = Pdfium.GetAnnotation(page, i);
            if (annotation == 0) continue;
            try
            {
                if (Pdfium.GetAnnotationKind(annotation) != PdfiumConstants.AnnotationWidget) continue;
                if (!appearancesReady) WriteAppearances(page);
                appearancesReady = true;
                _ = Pdfium.SetAnnotationText(annotation, "Subtype", PlainAnnotation);
            }
            finally
            {
                Pdfium.CloseAnnotation(annotation);
            }
        }
    }

    /// <summary>
    /// A document may leave to the reader the drawing of the values (NeedAppearances). PDFium does it while it
    /// lists the annotations, for fields only: a drawing sent out of sight is enough.
    /// </summary>
    private static unsafe void WriteAppearances(PdfiumPageHandle page)
    {
        uint pixel = 0;
        PdfRenderer.Render(page, (byte*)&pixel, 1, 1, new PdfiumMatrix(1, 0, 0, 1, -1e6f, -1e6f));
    }
}
