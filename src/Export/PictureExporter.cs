using PrinterApp.Documents;
using PrinterApp.Documents.Images;
using PrinterApp.Imaging;

namespace PrinterApp.Export;

/// <summary>Writes one page as a picture. Nothing in the file tells where the page comes from.</summary>
public static class PictureExporter
{
    /// <summary>The picture of an untouched page is written as it came, without compressing it again.</summary>
    /// <param name="output">Left open.</param>
    /// <exception cref="DocumentException">The page cannot be read.</exception>
    /// <exception cref="IOException">The output cannot be written.</exception>
    public static void WriteJpeg(IOpenDocument document, int page, Stream output, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(output);
        var original = document.GetOrigin(page) is { } origin ? OriginalPicture.ReadJpeg(origin) : null;
        output.Write(original ?? PageDrawing.ToJpeg(document, page, PictureQuality.Finest, cancellation));
    }

    /// <summary>Without any loss: larger than a JPEG for a photo.</summary>
    /// <inheritdoc cref="WriteJpeg"/>
    public static void WritePng(IOpenDocument document, int page, Stream output, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(output);
        var (image, resolution) = PageDrawing.Draw(document, page, int.MaxValue, cancellation);
        PngEncoder.Encode(image, resolution, output);
    }
}
