using PrinterApp.Imaging;

namespace PrinterApp.Documents.Images.Resampling;

/// <summary>Where resampled pixels are written: a target, or an intermediate image.</summary>
internal readonly record struct PixelOutput(Memory<byte> Pixels, int Width, int BytesPerPixel)
{
    public static PixelOutput To(PixelImage image) => new(image.Pixels, image.Width, image.BytesPerPixel);

    public static PixelOutput To(RgbaImage image) => new(image.Pixels, image.Width, RgbaImage.BytesPerPixel);

    public int Offset(int x, int y) => (y * Width + x) * BytesPerPixel;
}
