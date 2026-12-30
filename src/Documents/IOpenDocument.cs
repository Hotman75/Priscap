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

    /// <summary>Whether it carries a digital signature. Its validity is not checked.</summary>
    bool IsSigned => false;

    PageSize GetPageSize(int pageIndex);

    /// <summary>Pixels per inch of a page which is a picture: drawing it finer shows nothing more. Null for any other page.</summary>
    double? GetResolution(int pageIndex) => null;

    /// <summary>Null when the page can only be drawn.</summary>
    PageOrigin? GetOrigin(int pageIndex) => null;

    /// <summary>Whether the page comes from a file that a password was needed to open.</summary>
    bool IsProtected(int pageIndex) => false;

    /// <summary>Whether the end of the picture is missing from its file: that part is white.</summary>
    bool IsIncomplete(int pageIndex) => false;

    /// <summary>Draws over what the target already holds; nothing is drawn outside of the page or of the clip.</summary>
    /// <param name="toTarget">From the points of the page (origin at the top left, y downwards) to the pixels of the target.</param>
    /// <param name="clip">In pixels of the target.</param>
    void DrawPage(int pageIndex, PixelImage target, Matrix3x2 toTarget, PixelRectangle clip, CancellationToken cancellation = default);
}
