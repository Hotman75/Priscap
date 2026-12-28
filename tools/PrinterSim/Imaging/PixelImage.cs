namespace PrinterApp.PrinterSim.Imaging;

/// <param name="Channels">1 for gray, 3 for red, green and blue; one byte each.</param>
public sealed record PixelImage(int Width, int Height, int Channels, ReadOnlyMemory<byte> Pixels);
