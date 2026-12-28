using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using PrinterApp.PrinterSim.Imaging;

namespace PrinterApp.PrinterSim.Tests;

/// <summary>Reads the PNG images the simulator writes: gray or RGB, no line filter.</summary>
internal static class PngReader
{
    public static PixelImage Read(byte[] png)
    {
        Assert.Equal([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A], png[..8]);
        int width = 0, height = 0, channels = 0;
        using var compressed = new MemoryStream();
        for (var i = 8; i < png.Length;)
        {
            var length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(i));
            var data = png.AsSpan(i + 8, length);
            Assert.Equal(Crc(png.AsSpan(i + 4, length + 4)), BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(i + 8 + length)));
            switch (Encoding.ASCII.GetString(png, i + 4, 4))
            {
                case "IHDR":
                    (width, height) = (BinaryPrimitives.ReadInt32BigEndian(data), BinaryPrimitives.ReadInt32BigEndian(data[4..]));
                    Assert.Equal(8, data[8]);
                    channels = data[9] == 0 ? 1 : 3;
                    break;
                case "IDAT":
                    compressed.Write(data);
                    break;
            }
            i += length + 12;
        }
        compressed.Position = 0;
        using var lines = new ZLibStream(compressed, CompressionMode.Decompress);
        var stride = width * channels;
        var pixels = new byte[stride * height];
        for (var y = 0; y < height; y++)
        {
            Assert.Equal(0, lines.ReadByte());
            lines.ReadExactly(pixels, y * stride, stride);
        }
        return new(width, height, channels, pixels);
    }

    private static uint Crc(ReadOnlySpan<byte> data)
    {
        var crc = uint.MaxValue;
        foreach (var value in data)
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++) crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320 : crc >> 1;
        }
        return ~crc;
    }
}
