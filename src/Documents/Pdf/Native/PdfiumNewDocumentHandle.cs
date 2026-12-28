using System.Runtime.InteropServices;

namespace PrinterApp.Documents.Pdf.Native;

/// <summary>A document made in memory.</summary>
internal sealed class PdfiumNewDocumentHandle : SafeHandle
{
    /// <summary>Called inside of the lock of the library.</summary>
    public PdfiumNewDocumentHandle() : base(0, ownsHandle: true)
    {
        SetHandle(Pdfium.CreateDocument());
        if (IsInvalid) throw new DocumentException(DocumentError.TooLarge);
    }

    public override bool IsInvalid => handle == 0;

    protected override bool ReleaseHandle()
    {
        using (PdfiumLibrary.Enter()) Pdfium.CloseDocument(handle);
        return true;
    }
}
