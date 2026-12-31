using System.Numerics;
using PrinterApp.Documents;
using PrinterApp.Imaging;

namespace PrinterApp.App.Documents;

/// <summary>The pages of one file, each of them a picture of its own.</summary>
/// <param name="pages">Belong to this document from now on.</param>
internal sealed class PictureStack(IReadOnlyList<IOpenDocument> pages) : IOpenDocument
{
    public int PageCount => pages.Count;

    public PageSize GetPageSize(int pageIndex) => pages[pageIndex].GetPageSize(0);

    public double? GetResolution(int pageIndex) => pages[pageIndex].GetResolution(0);

    public PageOrigin? GetOrigin(int pageIndex) => pages[pageIndex].GetOrigin(0);

    public bool IsIncomplete(int pageIndex) => pages[pageIndex].IsIncomplete(0);

    public void DrawPage(int pageIndex, PixelImage target, Matrix3x2 toTarget, PixelRectangle clip, CancellationToken cancellation = default)
    {
        try
        {
            pages[pageIndex].DrawPage(0, target, toTarget, clip, cancellation);
        }
        catch (DocumentException e)
        {
            throw DocumentException.OnPage(pageIndex, e);
        }
    }

    public void Dispose()
    {
        foreach (var page in pages) page.Dispose();
    }
}
