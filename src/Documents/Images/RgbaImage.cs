namespace PrinterApp.Documents.Images;

/// <summary>Opaque sRGB pixels, 4 bytes each: red, green, blue, unused.</summary>
internal sealed record RgbaImage(int Width, int Height, byte[] Pixels)
{
    public const int BytesPerPixel = 4;
}
