using System.Buffers.Binary;

namespace PrinterApp.Documents.Tests.Making;

/// <summary>
/// A JPEG in cyan, magenta, yellow and black, as image editors write them: inverted, with an Adobe marker.
/// Each block of 8 pixels has one flat color, which only needs the first coefficient.
/// </summary>
internal static class CmykJpeg
{
    private const int Components = 4;
    private const int Categories = 12;

    /// <param name="blocks">Line by line, the inks of each block from 0 to 255.</param>
    public static byte[] Write(int blocksWide, (byte C, byte M, byte Y, byte K)[] blocks)
    {
        var (width, height) = (blocksWide * 8, blocks.Length / blocksWide * 8);
        var bits = new BitWriter();
        var last = new int[Components];
        foreach (var (c, m, y, k) in blocks)
        {
            byte[] inks = [c, m, y, k];
            for (var i = 0; i < Components; i++)
            {
                // With a quantizer of 8, the first coefficient is the level of the block, centered on zero.
                var level = 255 - inks[i] - 128;
                WriteDifference(bits, level - last[i]);
                last[i] = level;
                bits.Write(0, 1); // No other coefficient.
            }
        }
        return
        [
            0xFF, 0xD8,
            .. Segment(0xEE, [.. "Adobe"u8, 0, 100, 0, 0, 0, 0, 0]),
            .. Segment(0xDB, [0, .. Enumerable.Repeat((byte)8, 64)]),
            .. Segment(0xC0, [8, .. Word(height), .. Word(width), Components, 1, 0x11, 0, 2, 0x11, 0, 3, 0x11, 0, 4, 0x11, 0]),
            // Lengths first: twelve codes of 4 bits, one for each category; then one code of 1 bit, the end of block.
            .. Segment(0xC4, [0x00, 0, 0, 0, Categories, .. new byte[12], .. Enumerable.Range(0, Categories).Select(i => (byte)i)]),
            .. Segment(0xC4, [0x10, 1, .. new byte[15], 0x00]),
            .. Segment(0xDA, [Components, 1, 0, 2, 0, 3, 0, 4, 0, 0, 63, 0]),
            .. bits.End(),
            0xFF, 0xD9,
        ];
    }

    private static void WriteDifference(BitWriter bits, int value)
    {
        var category = value == 0 ? 0 : (int)Math.Log2(Math.Abs(value)) + 1;
        bits.Write(category, 4);
        bits.Write(value < 0 ? value + (1 << category) - 1 : value, category);
    }

    private static byte[] Segment(byte marker, byte[] data) => [0xFF, marker, .. Word(data.Length + 2), .. data];

    private static byte[] Word(int value)
    {
        var bytes = new byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(bytes, (ushort)value);
        return bytes;
    }

    private sealed class BitWriter
    {
        private readonly List<byte> _bytes = [];
        private int _current;
        private int _count;

        public void Write(int value, int length)
        {
            for (var i = length - 1; i >= 0; i--)
            {
                _current = (_current << 1) | ((value >> i) & 1);
                if (++_count < 8) continue;
                _bytes.Add((byte)_current);
                if (_current == 0xFF) _bytes.Add(0);
                (_current, _count) = (0, 0);
            }
        }

        public List<byte> End()
        {
            while (_count != 0) Write(1, 1);
            return _bytes;
        }
    }
}
