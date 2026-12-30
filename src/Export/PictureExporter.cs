using PrinterApp.Documents;
using PrinterApp.Documents.Images;
using PrinterApp.Imaging;

namespace PrinterApp.Export;

/// <summary>Writes pages as pictures. Nothing in the file tells where they come from.</summary>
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

    /// <summary>The picture of the page in a drawing of its size: its lines are not drawn again.</summary>
    /// <inheritdoc cref="WriteJpeg"/>
    public static void WriteSvg(IOpenDocument document, int page, Stream output, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(output);
        using var picture = new MemoryStream();
        WriteJpeg(document, page, picture, cancellation);
        SvgFile.Write(document.GetPageSize(page), picture.GetBuffer().AsSpan(0, (int)picture.Length), output);
    }

    /// <summary>All the pages in one file, without any loss.</summary>
    /// <param name="output">Left open.</param>
    /// <exception cref="DocumentException">A page cannot be read.</exception>
    /// <exception cref="IOException">The output cannot be written.</exception>
    /// <exception cref="TiffTooLargeException"/>
    public static void WriteTiff(IOpenDocument document, Stream output, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(output);
        var file = new TiffEncoder(output, document.PageCount);
        for (var page = 0; page < document.PageCount; page++)
        {
            cancellation.ThrowIfCancellationRequested();
            var (image, resolution) = PageDrawing.Draw(document, page, int.MaxValue, cancellation);
            file.Add(image, resolution, cancellation);
        }
    }
}
