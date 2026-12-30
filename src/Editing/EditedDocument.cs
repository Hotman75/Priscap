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
    private readonly ImmutableArray<ShownPage> _pages;
    private int _isDisposed;

    public EditedDocument(WorkSession session, IEnumerable<EditedPage> pages)
    {
        _session = session;
        var sources = session.Sources;
        _pages = [.. pages.Select(p => new ShownPage(
            sources[p.Source], p.SourcePage, PagePlacement.Of(sources[p.Source].Sizes[p.SourcePage], p.Geometry),
            p.Geometry, [.. p.Patches.Select(patch => (sources[patch.Source], patch.ToPage))]))];
        session.Hold();
    }

    public int PageCount => _pages.Length;

    public PageSize GetPageSize(int pageIndex) => Find(pageIndex).Placement.Size;

    public double? GetResolution(int pageIndex)
    {
        var (source, page, _, _, _) = Find(pageIndex);
        return Open(source, pageIndex).GetResolution(page);
    }

    public bool IsProtected(int pageIndex)
    {
        var (source, page, _, _, _) = Find(pageIndex);
        return Open(source, pageIndex).IsProtected(page);
    }

    public bool IsIncomplete(int pageIndex)
    {
        var (source, page, _, _, _) = Find(pageIndex);
        return Open(source, pageIndex).IsIncomplete(page);
    }

    public PageOrigin? GetOrigin(int pageIndex)
    {
        var (source, page, _, geometry, patches) = Find(pageIndex);
        // The page of the file does not have what was laid over it.
        if (geometry.Slant != 0 || !patches.IsEmpty) return null;
        return new(Open(source, pageIndex), page, geometry.Turns, geometry.Crop is { } c ? new(c.Left, c.Top, c.Width, c.Height) : null);
    }

    public void DrawPage(int pageIndex, PixelImage target, Matrix3x2 toTarget, PixelRectangle clip, CancellationToken cancellation = default)
    {
        var (source, page, placement, _, patches) = Find(pageIndex);
        try
        {
            var (matrix, visible) = (placement.FromSource * toTarget, placement.Clip(clip, toTarget));
            source.Open().DrawPage(page, target, matrix, visible, cancellation);
            foreach (var (patch, toPage) in patches) patch.Open().DrawPage(0, target, toPage * matrix, visible, cancellation);
        }
        catch (DocumentException e)
        {
            throw DocumentException.OnPage(pageIndex, e);
        }
    }

    private static IOpenDocument Open(WorkSource source, int pageIndex)
    {
        try
        {
            return source.Open();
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

    private ShownPage Find(int index)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _isDisposed) != 0, this);
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _pages.Length);
        return _pages[index];
    }

    private sealed record ShownPage(
        WorkSource Source, int Page, PagePlacement Placement, PageGeometry Geometry, ImmutableArray<(WorkSource Source, Matrix3x2 ToPage)> Patches);
}
