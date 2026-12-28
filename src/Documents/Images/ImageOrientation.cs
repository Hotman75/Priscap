using PrinterApp.Documents.Drawing;
using SkiaSharp;

namespace PrinterApp.Documents.Images;

/// <summary>The 8 values of the Exif orientation: how the stored pixels are turned to be seen upright.</summary>
internal static class ImageOrientation
{
    public static bool SwapsSides(SKEncodedOrigin origin) => origin >= SKEncodedOrigin.LeftTop;

    /// <summary>From the image as it is seen to the image as it is stored, whose sides are given.</summary>
    public static Affine ToStored(SKEncodedOrigin origin, double width, double height) => origin switch
    {
        SKEncodedOrigin.TopRight => new(-1, 0, 0, 1, width, 0),
        SKEncodedOrigin.BottomRight => new(-1, 0, 0, -1, width, height),
        SKEncodedOrigin.BottomLeft => new(1, 0, 0, -1, 0, height),
        SKEncodedOrigin.LeftTop => new(0, 1, 1, 0, 0, 0),
        SKEncodedOrigin.RightTop => new(0, -1, 1, 0, 0, height),
        SKEncodedOrigin.RightBottom => new(0, -1, -1, 0, width, height),
        SKEncodedOrigin.LeftBottom => new(0, 1, -1, 0, width, 0),
        _ => new(1, 0, 0, 1, 0, 0),
    };
}
