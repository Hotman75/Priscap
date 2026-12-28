namespace PrinterApp.Imaging;

/// <summary>An opaque image in memory: the lines follow each other from top to bottom, without padding.</summary>
public sealed class PixelImage
{
    public PixelImage(int width, int height, PixelFormat format, Memory<byte> pixels)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (!Enum.IsDefined(format)) throw new ArgumentOutOfRangeException(nameof(format));
        if (pixels.Length != (long)width * height * (int)format) throw new ArgumentException("The size does not match the dimensions.", nameof(pixels));
        (Width, Height, Format, Pixels) = (width, height, format, pixels);
    }

    public int Width { get; }
    public int Height { get; }
    public PixelFormat Format { get; }
    public Memory<byte> Pixels { get; }

    public int BytesPerPixel => (int)Format;
    public int BytesPerLine => Width * BytesPerPixel;

    public Span<byte> Line(int y) => Pixels.Span.Slice(y * BytesPerLine, BytesPerLine);

    public static PixelImage Create(int width, int height, PixelFormat format) =>
        new(width, height, format, new byte[checked(width * height * (int)format)]);
}
