namespace PrinterApp.Documents.Images;

/// <summary>The file behind a page that is a picture.</summary>
public static class OriginalPicture
{
    /// <returns>A JPEG file with the same pixels and nothing about where they come from. Null when the page has to be drawn.</returns>
    /// <exception cref="DocumentException"/>
    public static byte[]? ReadJpeg(PageOrigin origin)
    {
        ArgumentNullException.ThrowIfNull(origin);
        return origin is { Turns: 0, Crop: null, Document: ImageDocument { IsUpright: true } image } ? image.ReadJpegFile() : null;
    }
}
