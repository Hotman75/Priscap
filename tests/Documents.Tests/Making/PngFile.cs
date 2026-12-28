using System.Buffers.Binary;
using System.IO.Compression;

namespace PrinterApp.Documents.Tests.Making;

/// <summary>Writes the kinds of PNG that common encoders do not offer.</summary>
internal static class PngFile
{
    public const int Gray = 0;
    public const int Rgb = 2;
    public const int Rgba = 6;

    /// <param name="line">The bytes of a line.</param>
    public static byte[] Write(int width, int height, int bits, int color, Func<int, byte[]> line, int dpi = 0)
    {
        using var data = new MemoryStream();
        using (var zlib = new ZLibStream(data, CompressionLevel.SmallestSize))
            for (var y = 0; y < height; y++) zlib.Write([0, .. line(y)]);
        return Write(width, height, bits, color, data.ToArray(), dpi);
    }

    public static byte[] Write(int width, int height, int bits, int color, byte[] compressed, int dpi = 0)
    {
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        (header[8], header[9]) = ((byte)bits, (byte)color);
        return [0x89, .. "PNG\r\n"u8, 0x1A, 0x0A, .. Chunk("IHDR"u8, header), .. Density(dpi), .. Chunk("IDAT"u8, compressed), .. Chunk("IEND"u8, [])];
    }

    private static byte[] Density(int dpi)
    {
        if (dpi == 0) return [];
        var data = new byte[9];
        BinaryPrimitives.WriteInt32BigEndian(data, (int)Math.Round(dpi / 0.0254));
        BinaryPrimitives.WriteInt32BigEndian(data.AsSpan(4), (int)Math.Round(dpi / 0.0254));
        data[8] = 1;
        return Chunk("pHYs"u8, data);
    }

    private static byte[] Chunk(ReadOnlySpan<byte> kind, byte[] data)
    {
        byte[] body = [.. kind, .. data];
        var (length, sum) = (new byte[4], new byte[4]);
        BinaryPrimitives.WriteInt32BigEndian(length, data.Length);
        BinaryPrimitives.WriteUInt32BigEndian(sum, Checksum(body));
        return [.. length, .. body, .. sum];
    }

    private static uint Checksum(byte[] data)
    {
        var sum = uint.MaxValue;
        foreach (var value in data)
        {
            sum ^= value;
            for (var i = 0; i < 8; i++) sum = (sum >> 1) ^ ((sum & 1) * 0xEDB88320);
        }
        return ~sum;
    }
}
