using PrinterApp.PrinterSim.Imaging;

namespace PrinterApp.PrinterSim.Scanning;

/// <summary>A page in the format asked for.</summary>
internal static class ScannedPage
{
    public static (string Format, byte[] Data) Render(ScanSettings settings, int number)
    {
        var image = PageScanner.Scan(number, settings.Area, settings.Resolution, settings.InColor);
        return settings.Format switch
        {
            "image/png" => (settings.Format, PngEncoder.Encode(image, settings.Resolution)),
            "application/pdf" => (settings.Format, PdfWriter.Wrap(JpegEncoder.Encode(image, settings.Resolution), image, settings.Resolution)),
            // What the real printer gives for "application/octet-stream" is not known: JPEG is assumed.
            _ => ("image/jpeg", JpegEncoder.Encode(image, settings.Resolution)),
        };
    }
}
