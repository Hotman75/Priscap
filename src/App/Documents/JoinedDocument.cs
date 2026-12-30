using System.Numerics;
using PrinterApp.Documents;
using PrinterApp.Imaging;

namespace PrinterApp.App.Documents;

/// <summary>Several open documents printed as one, in their order. It keeps them open until disposed.</summary>
internal sealed class JoinedDocument : IOpenDocument
{
    private readonly IReadOnlyList<DocumentLoan> _parts;
    private readonly int[] _starts;

    /// <param name="parts">Belong to this document from now on.</param>
    public JoinedDocument(IReadOnlyList<DocumentLoan> parts)
    {
        _parts = parts;
        _starts = new int[parts.Count];
        foreach (var (i, part) in parts.Index())
        {
            _starts[i] = PageCount;
            PageCount += part.Document.PageCount;
        }
    }

    public int PageCount { get; }

    public IEnumerable<string> PartIds => _parts.SelectMany(p => p.Ids);

    public bool IsSigned => _parts.Any(p => p.Document.IsSigned);

    /// <summary>Which of the documents a page comes from.</summary>
    public int PartOf(int pageIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(pageIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(pageIndex, PageCount);
        // The last that starts there or before: one without pages starts where the next one does.
        return Array.FindLastIndex(_starts, start => start <= pageIndex);
    }

    public PageSize GetPageSize(int pageIndex) => Ask(pageIndex, (d, page) => d.GetPageSize(page));

    public double? GetResolution(int pageIndex) => Ask(pageIndex, (d, page) => d.GetResolution(page));

    public PageOrigin? GetOrigin(int pageIndex) => Ask(pageIndex, (d, page) => d.GetOrigin(page));

    public bool IsProtected(int pageIndex) => Ask(pageIndex, (d, page) => d.IsProtected(page));

    public bool IsIncomplete(int pageIndex) => Ask(pageIndex, (d, page) => d.IsIncomplete(page));

    public void DrawPage(int pageIndex, PixelImage target, Matrix3x2 toTarget, PixelRectangle clip, CancellationToken cancellation = default) =>
        Ask(pageIndex, (d, page) =>
        {
            d.DrawPage(page, target, toTarget, clip, cancellation);
            return true;
        });

    public void Dispose()
    {
        foreach (var part in _parts) part.Dispose();
    }

    private T Ask<T>(int pageIndex, Func<IOpenDocument, int, T> question)
    {
        var part = PartOf(pageIndex);
        try
        {
            return question(_parts[part].Document, pageIndex - _starts[part]);
        }
        catch (DocumentException e)
        {
            throw DocumentException.OnPage(pageIndex, e);
        }
    }
}
