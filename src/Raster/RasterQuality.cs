namespace PrinterApp.Raster;

/// <summary>The values of the IPP attribute print-quality, and 0 to let the printer choose.</summary>
public enum RasterQuality
{
    Default = 0,
    Draft = 3,
    Normal = 4,
    High = 5,
}
