using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using PrinterApp.Documents.Drawing;

namespace PrinterApp.Documents.Images.Resampling;

/// <summary>Red, green and blue computed together. No fused operation: every processor gives the same pixels.</summary>
internal static class FloatPixel
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector128<float> Load(ref byte pixels, int index)
    {
        var packed = Unsafe.ReadUnaligned<uint>(ref Unsafe.Add(ref pixels, (nint)index * RgbaImage.BytesPerPixel));
        var shorts = Vector128.WidenLower(Vector128.CreateScalar(packed).AsByte());
        return Vector128.ConvertToSingle(Vector128.WidenLower(shorts).AsInt32());
    }

    /// <summary>Writes 1 byte of gray, 3 of colors, or 4 for an <see cref="RgbaImage"/>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Store(Vector128<float> color, Span<byte> pixel)
    {
        var rounded = Vector128.ConvertToInt32(Vector128.Min(Vector128.Max(color, Vector128<float>.Zero), Vector128.Create(255f)) + Vector128.Create(0.5f));
        var (red, green, blue) = ((byte)rounded.GetElement(0), (byte)rounded.GetElement(1), (byte)rounded.GetElement(2));
        if (pixel.Length == 1)
        {
            pixel[0] = Luminance.Of(red, green, blue);
            return;
        }
        (pixel[0], pixel[1], pixel[2]) = (red, green, blue);
    }

    public static ref byte First(RgbaImage image) => ref MemoryMarshal.GetArrayDataReference(image.Pixels);
}
