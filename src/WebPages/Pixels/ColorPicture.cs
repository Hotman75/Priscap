using PrinterApp.Imaging;

namespace PrinterApp.WebPages.Pixels;

/// <summary>Reads the colors of a picture. Every picture of this project is in Rgb24, once its sheet is made.</summary>
internal static class ColorPicture
{
    public static Shade At(this PixelImage picture, int x, int y)
    {
        var pixel = picture.Pixels.Span.Slice(y * picture.BytesPerLine + x * 3, 3);
        return new(pixel[0], pixel[1], pixel[2]);
    }

    /// <summary>The nearest pixel, for a place that may be out of the picture.</summary>
    public static Shade Near(this PixelImage picture, double x, double y) =>
        picture.At(Math.Clamp((int)x, 0, picture.Width - 1), Math.Clamp((int)y, 0, picture.Height - 1));

    public static PixelImage Cut(this PixelImage picture, PixelRectangle place)
    {
        var part = PixelImage.Create(place.Width, place.Height, PixelFormat.Rgb24);
        for (var y = 0; y < place.Height; y++) picture.Line(place.Y + y).Slice(place.X * 3, place.Width * 3).CopyTo(part.Line(y));
        return part;
    }

    /// <summary>The pixels that a box covers, kept inside of the picture.</summary>
    /// <param name="scale">In pixels per unit of the box.</param>
    /// <returns>Null when nothing is left.</returns>
    public static PixelRectangle? PlaceOf(this PixelImage picture, Box box, double scale)
    {
        var (left, top) = (Math.Max(0, (int)(box.X * scale)), Math.Max(0, (int)(box.Y * scale)));
        var (right, bottom) = (Math.Min(picture.Width, (int)(box.Right * scale)), Math.Min(picture.Height, (int)(box.Bottom * scale)));
        return right > left && bottom > top ? new(left, top, right - left, bottom - top) : null;
    }
}
