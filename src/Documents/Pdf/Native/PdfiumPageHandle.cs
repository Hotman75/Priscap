using System.Runtime.InteropServices;

namespace PrinterApp.Documents.Pdf.Native;

/// <summary>Holds its document: closing the document first is allowed, PDFium sees the right order.</summary>
internal sealed class PdfiumPageHandle : SafeHandle
{
    private readonly PdfiumDocumentHandle _document;

    public PdfiumPageHandle(nint page, PdfiumDocumentHandle document) : base(0, ownsHandle: true)
    {
        _document = document;
        var held = false;
        document.DangerousAddRef(ref held);
        SetHandle(page);
    }

    /// <summary>PDFium keeps the state of one drawing per page: a second one waits for the end of the first.</summary>
    public SemaphoreSlim Drawing { get; } = new(1);

    public override bool IsInvalid => handle == 0;

    /// <summary>Keeps the page usable until the end of the lease, even when it is closed meanwhile.</summary>
    public Lease Hold()
    {
        var held = false;
        DangerousAddRef(ref held);
        return new Lease(this);
    }

    protected override bool ReleaseHandle()
    {
        using (PdfiumLibrary.Enter()) Pdfium.ClosePage(handle);
        _document.DangerousRelease();
        return true;
    }

    public readonly struct Lease(PdfiumPageHandle page) : IDisposable
    {
        public PdfiumPageHandle Page => page;

        public void Dispose() => page.DangerousRelease();
    }
}
