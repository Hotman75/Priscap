using System.Collections.Immutable;
using System.Numerics;
using PrinterApp.Documents;
using PrinterApp.Editing.Pages;
using PrinterApp.Editing.Work;
using PrinterApp.Imaging;

namespace PrinterApp.Editing;

/// <summary>The pages as they were when it was opened: what is edited afterwards does not change it.</summary>
internal sealed class EditedDocument : IOpenDocument
{
    private readonly WorkSession _session;
    private readonly ImmutableArray<(WorkSource Source, int Page, PagePlacement Placement)> _pages;
    private int _isDisposed;

    public EditedDocument(WorkSession session, IEnumerable<EditedPage> pages)
    {
        _session = session;
        var sources = session.Sources;
        _pages = [.. pages.Select(p => (sources[p.Source], p.SourcePage, PagePlacement.Of(sources[p.Source].Sizes[p.SourcePage], p.Geometry)))];
        session.Hold();
    }

    public int PageCount => _pages.Length;

    public PageSize GetPageSize(int pageIndex) => Find(pageIndex).Placement.Size;

    public void DrawPage(int pageIndex, PixelImage target, Matrix3x2 toTarget, PixelRectangle clip, CancellationToken cancellation = default)
    {
        var (source, page, placement) = Find(pageIndex);
        try
        {
            source.Open().DrawPage(page, target, placement.FromSource * toTarget, placement.Clip(clip, toTarget), cancellation);
        }
        catch (DocumentException e)
        {
            throw DocumentException.OnPage(pageIndex, e);
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _isDisposed, 1) == 0) _session.Release();
    }

    private (WorkSource Source, int Page, PagePlacement Placement) Find(int index)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _isDisposed) != 0, this);
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _pages.Length);
        return _pages[index];
    }
}
