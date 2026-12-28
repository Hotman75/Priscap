using System.Runtime.InteropServices;

namespace PrinterApp.Documents.Pdf.Native;

/// <summary>Owns the file as well: PDFium reads it until the document is closed.</summary>
internal sealed class PdfiumDocumentHandle : SafeHandle
{
    private readonly PdfSource _source;
    private GCHandle _sourceHandle;

    public PdfiumDocumentHandle(nint document, PdfSource source, GCHandle sourceHandle) : base(0, ownsHandle: true)
    {
        (_source, _sourceHandle) = (source, sourceHandle);
        SetHandle(document);
    }

    public override bool IsInvalid => handle == 0;

    protected override bool ReleaseHandle()
    {
        using (PdfiumLibrary.Enter()) Pdfium.CloseDocument(handle);
        _sourceHandle.Free();
        _source.Dispose();
        return true;
    }
}
