using System.Numerics;
using PrinterApp.Documents;
using PrinterApp.Imaging;

namespace PrinterApp.Editing.Pages;

/// <summary>From the page of the source to the page as it is shown.</summary>
internal readonly record struct PagePlacement(PageSize Size, Matrix3x2 FromSource, bool MustClip)
{
    public static PagePlacement Of(PageSize source, PageGeometry geometry)
    {
        var (width, height) = (source.Width, source.Height);
        // Without a slant, the zeros of the matrix must stay exact: straight pages take a faster and finer path.
        var matrix = geometry.Slant == 0
            ? Matrix3x2.Identity
            : Matrix3x2.CreateRotation((float)(geometry.Slant * Math.PI / 180), new((float)(width / 2), (float)(height / 2)));
        if (geometry.Crop is { } crop)
        {
            matrix *= Matrix3x2.CreateTranslation((float)(-crop.Left * width), (float)(-crop.Top * height));
            (width, height) = (crop.Width * width, crop.Height * height);
        }
        var (w, h) = ((float)width, (float)height);
        matrix *= geometry.Turns switch
        {
            1 => new Matrix3x2(0, 1, -1, 0, h, 0),
            2 => new Matrix3x2(-1, 0, 0, -1, w, h),
            3 => new Matrix3x2(0, -1, 1, 0, 0, w),
            _ => Matrix3x2.Identity,
        };
        var size = geometry.Turns % 2 == 0 ? new PageSize(width, height) : new PageSize(height, width);
        return new(size, matrix, geometry.Slant != 0 || geometry.Crop is not null);
    }

    /// <summary>
    /// What the source draws beyond the edges of the page must not be seen. The pixels are those whose center is
    /// in the page, as everywhere else. Exact for a page laid straight or by quarter turns, as all are.
    /// </summary>
    public PixelRectangle Clip(PixelRectangle clip, Matrix3x2 toTarget)
    {
        if (!MustClip) return clip;
        var a = Vector2.Transform(Vector2.Zero, toTarget);
        var b = Vector2.Transform(new((float)Size.Width, (float)Size.Height), toTarget);
        var (left, right) = Within(a.X, b.X, clip.X, clip.Width);
        var (top, bottom) = Within(a.Y, b.Y, clip.Y, clip.Height);
        return new(left, top, right - left, bottom - top);
    }

    private static (int Start, int End) Within(double a, double b, int start, int length)
    {
        var end = (double)start + length;
        var first = Math.Clamp(Math.Ceiling(Math.Min(a, b) - 0.5), start, end);
        var last = Math.Clamp(Math.Ceiling(Math.Max(a, b) - 0.5), first, end);
        return ((int)first, (int)last);
    }
}
