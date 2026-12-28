using SkiaSharp;

namespace PrinterApp.Imaging;

/// <summary>Writes PNG files, in gray or in color, without a color profile: they are read as sRGB.</summary>
public static class PngEncoder
{
    /// <param name="resolution">In pixels per inch.</param>
    public static void Encode(PixelImage image, double resolution, Stream output)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(output);
        if (!(resolution > 0 && double.IsFinite(resolution))) throw new ArgumentOutOfRangeException(nameof(resolution));
        using var bitmap = PixelCopy.Of(image);
        using var pixels = bitmap.PeekPixels();
        // Kept in memory first: an error of the output must not go through native code.
        using var file = new SKDynamicMemoryWStream();
        if (!pixels.Encode(file, SKPngEncoderOptions.Default)) throw new InvalidOperationException("The PNG encoder refused the image.");
        using var data = file.DetachAsData();
        PngResolution.Write(data.AsSpan(), resolution, output);
    }
}
