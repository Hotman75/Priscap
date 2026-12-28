using SkiaSharp;

namespace PrinterApp.Imaging;

/// <summary>Writes baseline JPEG files, in gray or in color, without a color profile: printers read them as sRGB.</summary>
public static class JpegEncoder
{
    /// <summary>In pixels, for each side: the limit of libjpeg, slightly under the 65535 of the format.</summary>
    public const int MaximumSide = 65500;

    /// <exception cref="ArgumentException">JPEG cannot hold this image.</exception>
    public static void Encode(PixelImage image, JpegSettings settings, Stream output)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(output);
        if (image.Width > MaximumSide || image.Height > MaximumSide)
            throw new ArgumentException($"A JPEG side has {MaximumSide} pixels at most: {image.Width} x {image.Height} is too large.", nameof(image));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(settings.Resolution);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(settings.Resolution, ushort.MaxValue);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(settings.Quality);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(settings.Quality, 100);
        var downsample = settings.Content switch
        {
            JpegContent.Text => SKJpegEncoderDownsample.Downsample444,
            JpegContent.Photo => SKJpegEncoderDownsample.Downsample420,
            _ => throw new ArgumentOutOfRangeException(nameof(settings), settings.Content, "Unknown content."),
        };

        using var bitmap = PixelCopy.Of(image);
        using var pixels = bitmap.PeekPixels();
        // Kept in memory first: an error of the output must not go through native code.
        using var file = new SKDynamicMemoryWStream();
        if (!pixels.Encode(file, new SKJpegEncoderOptions(settings.Quality, downsample, SKJpegEncoderAlphaOption.Ignore)))
            throw new InvalidOperationException("The JPEG encoder refused the image.");
        using var data = file.DetachAsData();
        JpegResolution.Write(data.AsSpan(), (ushort)settings.Resolution, output);
    }
}
