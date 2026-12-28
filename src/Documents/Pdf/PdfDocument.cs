using System.Numerics;
using PrinterApp.Documents.Drawing;
using PrinterApp.Documents.Pdf.Native;
using PrinterApp.Imaging;

namespace PrinterApp.Documents.Pdf;

/// <summary>Closing it does not wait for the drawings under way: they end normally, and the last one closes the file.</summary>
internal sealed class PdfDocument : IOpenDocument
{
    private readonly PdfSource _source;
    private readonly PdfiumDocumentHandle _document;

    /// <summary>The last page drawn: reading it again for each strip or each zoom would cost more than drawing it.</summary>
    private (int Index, PdfiumPageHandle Handle)? _page;

    /// <summary>The handles cannot tell: they stay open as long as a drawing holds them.</summary>
    private volatile bool _disposed;

    private PdfDocument(PdfSource source, PdfiumDocumentHandle document, int pageCount) =>
        (_source, _document, PageCount) = (source, document, pageCount);

    public int PageCount { get; }

    public static PdfDocument Open(Stream content, string? password, CancellationToken cancellation)
    {
        var source = new PdfSource(content);
        var document = PdfLoader.Load(source, password);
        try
        {
            cancellation.ThrowIfCancellationRequested();
            int count;
            using (PdfiumLibrary.Enter()) count = Pdfium.GetPageCount(document);
            return count > 0 ? new(source, document, count) : throw new DocumentException(DocumentError.Empty);
        }
        catch
        {
            document.Dispose();
            throw;
        }
    }

    public PageSize GetPageSize(int pageIndex)
    {
        CheckIndex(pageIndex);
        PdfiumSize size;
        using (PdfiumLibrary.Enter())
            if (Pdfium.GetPageSize(_document, pageIndex, out size) == 0) throw Refused();
        if (!(size.Width > 0 && size.Height > 0)) throw new DocumentException(DocumentError.Damaged);
        if (!(Math.Max(size.Width, size.Height) <= DocumentLimits.PageSide)) throw new DocumentException(DocumentError.TooLarge);
        return new(size.Width, size.Height);
    }

    public void DrawPage(int pageIndex, PixelImage target, Matrix3x2 toTarget, PixelRectangle clip, CancellationToken cancellation = default)
    {
        cancellation.ThrowIfCancellationRequested();
        var size = GetPageSize(pageIndex);
        // Under one point there is nothing to see.
        if (size.Width < 1 || size.Height < 1) return;
        var matrix = Affine.From(toTarget);
        if (PageArea.Find(target, clip, matrix, size.Width, size.Height) is not { } area) return;
        using var page = HoldPage(pageIndex);
        PdfRenderer.Draw(page.Page, target, matrix, size, area, cancellation);
        _source.ThrowIfFailed();
    }

    public void Dispose()
    {
        _disposed = true;
        using (PdfiumLibrary.Enter())
        {
            _page?.Handle.Dispose();
            _page = null;
            _document.Dispose();
        }
    }

    private PdfiumPageHandle.Lease HoldPage(int index)
    {
        using (PdfiumLibrary.Enter())
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_page is { } current && current.Index == index) return current.Handle.Hold();
            var loaded = Pdfium.LoadPage(_document, index);
            if (loaded == 0) throw Refused();
            var page = new PdfiumPageHandle(loaded, _document);
            try
            {
                PdfFormFields.MakeDrawable(page);
            }
            catch
            {
                page.Dispose();
                throw;
            }
            _page?.Handle.Dispose();
            _page = (index, page);
            return page.Hold();
        }
    }

    /// <summary>PDFium gives no reason: a disk that fails looks like a damaged file.</summary>
    private DocumentException Refused()
    {
        _source.ThrowIfFailed();
        return new(DocumentError.Damaged);
    }

    private void CheckIndex(int index)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, PageCount);
    }
}
