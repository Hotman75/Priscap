namespace PrinterApp.PrinterSim.Documents;

/// <summary>A decoded page, with its pixels exactly as sent.</summary>
/// <param name="ColorSpace">The number of the PWG header: 18 for gray, 19 for sRGB, and so on.</param>
public sealed record RasterPage(
    int Width, int Height, int HorizontalResolution, int VerticalResolution, int BitsPerPixel, int ColorSpace, ReadOnlyMemory<byte> Pixels);
