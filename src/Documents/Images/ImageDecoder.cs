using System.Runtime.InteropServices;
using SkiaSharp;

namespace PrinterApp.Documents.Images;

internal static class ImageDecoder
{
    private static readonly float[] JpegReductions = [1, 0.5f, 0.25f, 0.125f];

    /// <summary>Reads the header only.</summary>
    /// <param name="source">The codec reads it until it is closed, then closes it.</param>
    /// <exception cref="DocumentException"/>
    public static SKCodec Open(ImageSource source)
    {
        var codec = SKCodec.Create(source, out var result);
        if (codec is null) source.ThrowIfFailed();
        if (codec is null) throw new DocumentException(result == SKCodecResult.Unimplemented ? DocumentError.UnsupportedFormat : DocumentError.Damaged);
        var error = (codec.Info.Width, codec.Info.Height) switch
        {
            ( <= 0, _) or (_, <= 0) => DocumentError.Damaged,
            var (width, height) when (long)width * height > DocumentLimits.AnnouncedPixels => DocumentError.TooLarge,
            _ => FindSize(codec) is null ? DocumentError.TooLarge : (DocumentError?)null,
        };
        if (error is null) return codec;
        codec.Dispose();
        throw new DocumentException(error.Value);
    }

    /// <summary>The first image of the file, in sRGB, on white. A JPEG cut before its end keeps what was read: its top, or all of it but coarser when it is progressive. Any other cut file is refused.</summary>
    /// <exception cref="DocumentException"/>
    public static unsafe (RgbaImage Image, bool IsIncomplete) Decode(SKCodec codec, ImageSource source)
    {
        var size = FindSize(codec) ?? throw new DocumentException(DocumentError.TooLarge);
        using var srgb = SKColorSpace.CreateSrgb();
        var info = new SKImageInfo(size.Width, size.Height, SKColorType.Rgba8888, codec.Info.IsOpaque ? SKAlphaType.Opaque : SKAlphaType.Premul, srgb);
        // Not left with what the memory held, in case the codec skips a part.
        byte[] pixels;
        try
        {
            pixels = new byte[checked(size.Width * size.Height * RgbaImage.BytesPerPixel)];
        }
        catch (OutOfMemoryException e)
        {
            throw new DocumentException(DocumentError.TooLarge, e);
        }
        SKCodecResult result;
        fixed (byte* first = pixels) result = codec.GetPixels(info, (nint)first);
        source.ThrowIfFailed();
        // A cut progressive JPEG is said to be a success.
        if (codec.EncodedFormat == SKEncodedImageFormat.Jpeg && (result == SKCodecResult.IncompleteInput || (result == SKCodecResult.Success && source.HasRunOut)))
        {
            KeepReadLines(codec, info, pixels);
            source.ThrowIfFailed();
            return (new(size.Width, size.Height, pixels), true);
        }
        if (result != SKCodecResult.Success)
            throw new DocumentException(result == SKCodecResult.Unimplemented ? DocumentError.UnsupportedFormat : DocumentError.Damaged);
        if (info.AlphaType == SKAlphaType.Premul) PutOnWhite(pixels);
        return (new(size.Width, size.Height, pixels), false);
    }

    /// <summary>
    /// Decoded again line by line, the only way to know where the picture stops. A cut progressive JPEG cannot be:
    /// the first decoding is kept, up to the last line it wrote.
    /// </summary>
    private static unsafe void KeepReadLines(SKCodec codec, SKImageInfo info, byte[] pixels)
    {
        int lines;
        if (codec.StartScanlineDecode(info) == SKCodecResult.Success)
            fixed (byte* first = pixels) lines = codec.GetScanlines((nint)first, info.Height, info.RowBytes);
        else
            lines = (pixels.AsSpan().LastIndexOfAnyExcept((byte)0) + info.RowBytes) / info.RowBytes;
        if (lines <= 0) throw new DocumentException(DocumentError.Damaged);
        pixels.AsSpan(Math.Min(lines, info.Height) * info.RowBytes).Fill(byte.MaxValue);
    }

    private static SKSizeI? FindSize(SKCodec codec)
    {
        if (codec.EncodedFormat != SKEncodedImageFormat.Jpeg) return Fits(codec.Info.Size) ? codec.Info.Size : null;
        foreach (var reduction in JpegReductions)
            if (codec.GetScaledDimensions(reduction) is var size && Fits(size)) return size;
        return null;

        static bool Fits(SKSizeI size) => (long)size.Width * size.Height <= DocumentLimits.DecodedPixels;
    }

    private static void PutOnWhite(byte[] pixels)
    {
        foreach (ref var pixel in MemoryMarshal.Cast<byte, uint>(pixels.AsSpan()))
        {
            // The colors are already multiplied by the opacity: no sum goes over 255.
            var missing = 255 - (pixel >> 24);
            if (missing != 0) pixel += missing * 0x00010101;
        }
    }
}
