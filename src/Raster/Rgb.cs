namespace PrinterApp.Raster;

/// <summary>Three bytes, as they are in a line of color pixels.</summary>
internal readonly record struct Rgb(byte Red, byte Green, byte Blue);
