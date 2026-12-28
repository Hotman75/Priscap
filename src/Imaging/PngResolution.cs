using System.Buffers.Binary;

namespace PrinterApp.Imaging;

/// <summary>The library writes no resolution. This adds it right after the header, which has a fixed length.</summary>
internal static class PngResolution
{
    private const int HeaderEnd = 8 + 25;
    private const double InchesPerMeter = 39.37007874015748;
    private const byte PerMeter = 1;

    public static void Write(ReadOnlySpan<byte> png, double resolution, Stream output)
    {
        // Length (4), name (4), across (4), down (4), unit (1), checksum (4).
        Span<byte> block = stackalloc byte[21];
        var dots = (uint)Math.Clamp(Math.Round(resolution * InchesPerMeter), 1, int.MaxValue);
        BinaryPrimitives.WriteUInt32BigEndian(block, 9);
        "pHYs"u8.CopyTo(block[4..]);
        BinaryPrimitives.WriteUInt32BigEndian(block[8..], dots);
        BinaryPrimitives.WriteUInt32BigEndian(block[12..], dots);
        block[16] = PerMeter;
        BinaryPrimitives.WriteUInt32BigEndian(block[17..], Checksum(block[4..17]));
        output.Write(png[..HeaderEnd]);
        output.Write(block);
        output.Write(png[HeaderEnd..]);
    }

    /// <summary>The CRC-32 of the format.</summary>
    private static uint Checksum(ReadOnlySpan<byte> data)
    {
        var crc = uint.MaxValue;
        foreach (var value in data)
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++) crc = (crc & 1) != 0 ? crc >> 1 ^ 0xEDB88320 : crc >> 1;
        }
        return ~crc;
    }
}
