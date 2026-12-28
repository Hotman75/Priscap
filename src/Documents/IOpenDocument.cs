using System.Numerics;
using PrinterApp.Imaging;

namespace PrinterApp.Documents;

/// <summary>
/// The only way to draw a page: preview, printing and export all go through it, and so show the same
/// thing. Safe to call from several threads.
/// </summary>
public interface IOpenDocument : IDisposable
{
    int PageCount { get; }

    PageSize GetPageSize(int pageIndex);

    /// <summary>Draws over what the target already holds; nothing is drawn outside of the page or of the clip.</summary>
    /// <param name="toTarget">From the points of the page (origin at the top left, y downwards) to the pixels of the target.</param>
    /// <param name="clip">In pixels of the target.</param>
    void DrawPage(int pageIndex, PixelImage target, Matrix3x2 toTarget, PixelRectangle clip, CancellationToken cancellation = default);
}
