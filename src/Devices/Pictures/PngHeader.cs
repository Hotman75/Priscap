using System.Buffers.Binary;

namespace PrinterApp.Devices.Pictures;

/// <summary>The first bytes of a PNG file. What a device sends is never trusted to be the picture it announces.</summary>
public static class PngHeader
{
    private const int Length = 24;

    private static ReadOnlySpan<byte> Start => [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R'];

    /// <returns>The size in pixels, or null when it is not a PNG file.</returns>
    public static (int Width, int Height)? Read(ReadOnlySpan<byte> file)
    {
        if (file.Length < Length || !file.StartsWith(Start)) return null;
        var width = BinaryPrimitives.ReadInt32BigEndian(file[16..]);
        var height = BinaryPrimitives.ReadInt32BigEndian(file[20..]);
        return width > 0 && height > 0 ? (width, height) : null;
    }
}
