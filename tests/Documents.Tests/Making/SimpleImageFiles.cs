using System.Buffers.Binary;

namespace PrinterApp.Documents.Tests.Making;

/// <summary>BMP and GIF, without compression.</summary>
internal static class SimpleImageFiles
{
    public static byte[] Bmp(int width, int height, int dpi, Func<int, int, (byte R, byte G, byte B)> color)
    {
        var stride = (width * 3 + 3) & ~3;
        var file = new byte[54 + stride * height];
        "BM"u8.CopyTo(file);
        int[] header = [40, width, height, 1 | (24 << 16), 0, stride * height, (int)Math.Round(dpi / 0.0254), (int)Math.Round(dpi / 0.0254), 0, 0];
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(2), file.Length);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(10), 54);
        for (var i = 0; i < header.Length; i++) BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(14 + i * 4), header[i]);
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var (r, g, b) = color(x, height - 1 - y);
                ((ReadOnlySpan<byte>)[b, g, r]).CopyTo(file.AsSpan(54 + y * stride + x * 3));
            }
        return file;
    }

    /// <summary>Two images of four colors (transparent, red, blue, black): only the first is a page.</summary>
    public static byte[] AnimatedGif(int size, Func<int, int, int> first, Func<int, int, int> second)
    {
        byte[] palette = [0, 255, 0, 255, 0, 0, 0, 0, 255, 0, 0, 0];
        return
        [
            .. "GIF89a"u8, (byte)size, 0, (byte)size, 0, 0b1000_0001, 0, 0, .. palette,
            .. Frame(size, first), .. Frame(size, second), 0x3B,
        ];
    }

    private static byte[] Frame(int size, Func<int, int, int> color)
    {
        // Codes of 3 bits: a "clear" before every other pair keeps them from growing.
        const int Clear = 4;
        const int End = 5;
        var codes = new List<int>();
        for (var i = 0; i < size * size; i++)
        {
            if (i % 2 == 0) codes.Add(Clear);
            codes.Add(color(i % size, i / size));
        }
        codes.Add(End);
        var bytes = new byte[(codes.Count * 3 + 7) / 8];
        for (var bit = 0; bit < codes.Count * 3; bit++) bytes[bit / 8] |= (byte)(((codes[bit / 3] >> (bit % 3)) & 1) << (bit % 8));
        return
        [
            0x21, 0xF9, 4, 0b0000_0001, 10, 0, 0, 0,
            0x2C, 0, 0, 0, 0, (byte)size, 0, (byte)size, 0, 0, 2,
            .. bytes.Chunk(255).SelectMany(b => (byte[])[(byte)b.Length, .. b]), 0,
        ];
    }
}
