namespace PrinterApp.Imaging;

/// <summary>The value is the number of bytes per pixel.</summary>
public enum PixelFormat
{
    /// <summary>0 is black, 255 is white.</summary>
    Gray8 = 1,

    /// <summary>Red, green, blue, in the sRGB color space.</summary>
    Rgb24 = 3,
}
