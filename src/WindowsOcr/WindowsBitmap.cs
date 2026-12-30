using System.Runtime.InteropServices.WindowsRuntime;
using PrinterApp.Imaging;
using Windows.Graphics.Imaging;

namespace PrinterApp.WindowsOcr;

internal static class WindowsBitmap
{
    private const int BytesPerPixel = 4;

    public static SoftwareBitmap From(PixelImage picture)
    {
        var source = picture.Pixels.Span;
        var target = new byte[checked(picture.Width * picture.Height * BytesPerPixel)];
        var step = picture.BytesPerPixel;
        var (green, blue) = picture.Format == PixelFormat.Rgb24 ? (1, 2) : (0, 0);
        for (int from = 0, to = 0; from < source.Length; from += step, to += BytesPerPixel)
        {
            target[to] = source[from + blue];
            target[to + 1] = source[from + green];
            target[to + 2] = source[from];
            target[to + 3] = byte.MaxValue;
        }
        return SoftwareBitmap.CreateCopyFromBuffer(target.AsBuffer(), BitmapPixelFormat.Bgra8, picture.Width, picture.Height, BitmapAlphaMode.Premultiplied);
    }
}
