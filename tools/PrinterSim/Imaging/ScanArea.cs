namespace PrinterApp.PrinterSim.Imaging;

/// <summary>A part of the page, in 1/300 of an inch.</summary>
public readonly record struct ScanArea(int X, int Y, int Width, int Height);
