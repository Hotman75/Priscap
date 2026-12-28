namespace PrinterApp.Raster;

/// <summary>What the pixels mean. The value is the number of PWG 5102.4, table 3.</summary>
public enum RasterColorSpace
{
    /// <summary>One byte of ink: 0 is no ink, 255 is black.</summary>
    Black = 3,

    /// <summary>One byte of light: 0 is black, 255 is white.</summary>
    Sgray = 18,

    /// <summary>Red, green, blue, one byte each.</summary>
    Srgb = 19,
}
