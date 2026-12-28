using System.Buffers.Binary;
using PrinterApp.PrinterSim.Imaging;

namespace PrinterApp.PrinterSim.Tests;

/// <summary>
/// Reads baseline JPEG images without colour subsampling, from the text of the standard (ITU-T T.81)
/// and apart from the encoder, so that they cannot share a mistake.
/// </summary>
internal sealed class JpegReader
{
    private static readonly int[] ZigZag = BuildZigZag();

    private readonly byte[] _data;
    private readonly int[][] _steps = new int[4][];
    private readonly Dictionary<(int Length, int Code), byte>[] _tables = new Dictionary<(int, int), byte>[32];
    private int _position, _bits, _bitCount, _width, _height, _channels;

    private JpegReader(byte[] data) => _data = data;

    public static PixelImage Read(byte[] data) => new JpegReader(data).Read();

    private PixelImage Read()
    {
        Assert.Equal([0xFF, 0xD8], _data[..2]);
        _position = 2;
        while (true)
        {
            Assert.Equal(0xFF, _data[_position]);
            var marker = _data[_position + 1];
            var length = BinaryPrimitives.ReadUInt16BigEndian(_data.AsSpan(_position + 2));
            var content = _data.AsSpan(_position + 4, length - 2);
            _position += 2 + length;
            switch (marker)
            {
                case 0xDB:
                    _steps[content[0]] = [.. content[1..].ToArray().Select(b => (int)b)];
                    break;
                case 0xC4:
                    ReadTable(content);
                    break;
                case 0xC0:
                    _height = BinaryPrimitives.ReadUInt16BigEndian(content[1..]);
                    _width = BinaryPrimitives.ReadUInt16BigEndian(content[3..]);
                    _channels = content[5];
                    for (var c = 0; c < _channels; c++) Assert.Equal(0x11, content[7 + 3 * c]);
                    break;
                case 0xDA:
                    var image = ReadPixels();
                    Assert.Equal([0xFF, 0xD9], _data[_position..]);
                    return image;
            }
        }
    }

    private void ReadTable(ReadOnlySpan<byte> content)
    {
        var table = _tables[content[0]] = [];
        var (code, next) = (0, 17);
        for (var length = 1; length <= 16; length++, code <<= 1)
        {
            for (var i = 0; i < content[length]; i++) table[(length, code++)] = content[next++];
        }
    }

    private PixelImage ReadPixels()
    {
        var planes = new double[_width * _height * _channels];
        var previous = new int[_channels];
        for (var top = 0; top < _height; top += 8)
        {
            for (var left = 0; left < _width; left += 8)
            {
                for (var c = 0; c < _channels; c++) ReadBlock(planes, left, top, c, ref previous[c]);
            }
        }
        var pixels = new byte[planes.Length];
        for (var i = 0; i < pixels.Length; i += _channels)
        {
            if (_channels == 1) pixels[i] = Level(planes[i] + 128);
            else
            {
                var (y, blue, red) = (planes[i] + 128, planes[i + 1], planes[i + 2]);
                pixels[i] = Level(y + 1.402 * red);
                pixels[i + 1] = Level(y - 0.344136 * blue - 0.714136 * red);
                pixels[i + 2] = Level(y + 1.772 * blue);
            }
        }
        return new(_width, _height, _channels, pixels);
    }

    private static byte Level(double value) => (byte)Math.Clamp(Math.Round(value), 0, 255);

    private void ReadBlock(double[] planes, int left, int top, int channel, ref int previous)
    {
        var table = channel == 0 ? 0 : 1;
        var steps = _steps[table];
        var block = new double[64];
        previous += ReadValue(ReadSymbol(_tables[table]));
        block[0] = previous * steps[0];
        for (var i = 1; i < 64; i++)
        {
            var symbol = ReadSymbol(_tables[16 + table]);
            if (symbol == 0) break;
            i += symbol >> 4;
            block[ZigZag[i]] = ReadValue(symbol & 15) * steps[i];
        }
        for (var i = 0; i < 64; i++)
        {
            var (x, y) = (left + i % 8, top + i / 8);
            if (x < _width && y < _height) planes[(y * _width + x) * _channels + channel] = Sample(block, i % 8, i / 8);
        }
    }

    private static readonly double[] Cosines =
        [.. from u in Enumerable.Range(0, 8) from x in Enumerable.Range(0, 8) select (u == 0 ? Math.Sqrt(0.5) : 1) * Math.Cos((2 * x + 1) * u * Math.PI / 16) / 2];

    private static double Sample(double[] block, int x, int y)
    {
        var sum = 0.0;
        for (var i = 0; i < 64; i++)
        {
            if (block[i] != 0) sum += block[i] * Cosines[i % 8 * 8 + x] * Cosines[i / 8 * 8 + y];
        }
        return sum;
    }

    private byte ReadSymbol(Dictionary<(int, int), byte> table)
    {
        var code = 0;
        for (var length = 1; length <= 16; length++)
        {
            code = (code << 1) | ReadBit();
            if (table.TryGetValue((length, code), out var symbol)) return symbol;
        }
        throw new InvalidDataException("Unknown code.");
    }

    private int ReadValue(int size)
    {
        var value = 0;
        for (var i = 0; i < size; i++) value = (value << 1) | ReadBit();
        return size > 0 && value < 1 << (size - 1) ? value - (1 << size) + 1 : value;
    }

    private int ReadBit()
    {
        if (_bitCount == 0)
        {
            (_bits, _bitCount) = (_data[_position++], 8);
            if (_bits == 0xFF) Assert.Equal(0, _data[_position++]);
        }
        return (_bits >> --_bitCount) & 1;
    }

    /// <summary>From one diagonal to the next, in turn upwards and downwards.</summary>
    private static int[] BuildZigZag() =>
        [.. Enumerable.Range(0, 64).OrderBy(i => i % 8 + i / 8).ThenBy(i => (i % 8 + i / 8) % 2 == 0 ? i % 8 : i / 8)];
}
