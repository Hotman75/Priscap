using PrinterApp.Documents.Opening;

namespace PrinterApp.Documents.Images.Metadata;

/// <summary>Dots per inch, as the file tells it: nothing is checked here.</summary>
internal readonly record struct ImageResolution(double X, double Y)
{
    private const double InchesPerMeter = 39.37007874015748;

    public static ImageResolution PerMeter(double x, double y) => new(x / InchesPerMeter, y / InchesPerMeter);

    /// <returns>Null when the file says nothing. GIF has no field for it.</returns>
    public static ImageResolution? Read(Stream content, FileKind kind) => kind switch
    {
        FileKind.Jpeg => JpegMetadata.ReadResolution(content),
        FileKind.Png => PngMetadata.ReadResolution(content),
        FileKind.WebP => WebPMetadata.ReadResolution(content),
        FileKind.Bmp => BmpMetadata.ReadResolution(content),
        _ => null,
    };
}
