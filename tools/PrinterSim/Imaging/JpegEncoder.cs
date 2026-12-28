using System.Buffers.Binary;
using System.Numerics;

namespace PrinterApp.PrinterSim.Imaging;

/// <summary>A small baseline JPEG encoder: gray or colour, without colour subsampling.</summary>
internal static class JpegEncoder
{
    private const int Quality = 95, BlockSize = 8;

    private static readonly byte[] LuminanceSteps = JpegBlock.Quantization(JpegTables.LuminanceQuantization, Quality);
    private static readonly byte[] ChrominanceSteps = JpegBlock.Quantization(JpegTables.ChrominanceQuantization, Quality);

    public static byte[] Encode(PixelImage image, int dotsPerInch)
    {
        using var output = new MemoryStream();
        WriteHeaders(output, image, (ushort)dotsPerInch);
        WriteBlocks(new(output), image);
        output.Write([0xFF, 0xD9]);
        return output.ToArray();
    }

    private static void WriteHeaders(MemoryStream output, PixelImage image, ushort density)
    {
        output.Write([0xFF, 0xD8]);
        WriteSegment(output, 0xE0, [.. "JFIF\0"u8, 1, 1, 1, .. Number(density), .. Number(density), 0, 0]);
        WriteSegment(output, 0xDB, [0, .. JpegTables.ZigZag.Select(p => LuminanceSteps[p])]);
        if (image.Channels == 3) WriteSegment(output, 0xDB, [1, .. JpegTables.ZigZag.Select(p => ChrominanceSteps[p])]);

        var components = Enumerable.Range(1, image.Channels).ToList();
        WriteSegment(output, 0xC0, [8, .. Number((ushort)image.Height), .. Number((ushort)image.Width), (byte)image.Channels,
            .. components.SelectMany(c => new byte[] { (byte)c, 0x11, (byte)(c == 1 ? 0 : 1) })]);
        WriteTable(output, 0x00, JpegTables.LuminanceDc);
        WriteTable(output, 0x10, JpegTables.LuminanceAc);
        if (image.Channels == 3)
        {
            WriteTable(output, 0x01, JpegTables.ChrominanceDc);
            WriteTable(output, 0x11, JpegTables.ChrominanceAc);
        }
        WriteSegment(output, 0xDA, [(byte)image.Channels, .. components.SelectMany(c => new[] { (byte)c, (byte)(c == 1 ? 0 : 0x11) }), 0, 63, 0]);
    }

    private static void WriteTable(MemoryStream output, byte identifier, JpegHuffmanTable table) =>
        WriteSegment(output, 0xC4, [identifier, .. table.Counts, .. table.Symbols]);

    private static void WriteSegment(MemoryStream output, byte marker, byte[] content)
    {
        output.Write([0xFF, marker, .. Number((ushort)(content.Length + 2))]);
        output.Write(content);
    }

    private static byte[] Number(ushort value)
    {
        var bytes = new byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(bytes, value);
        return bytes;
    }

    private static void WriteBlocks(JpegBitWriter bits, PixelImage image)
    {
        Span<float> samples = stackalloc float[BlockSize * BlockSize];
        Span<int> coefficients = stackalloc int[BlockSize * BlockSize];
        var previous = new int[image.Channels];
        for (var top = 0; top < image.Height; top += BlockSize)
        {
            for (var left = 0; left < image.Width; left += BlockSize)
            {
                for (var channel = 0; channel < image.Channels; channel++)
                {
                    ReadBlock(image, left, top, channel, samples);
                    JpegBlock.Transform(samples, channel == 0 ? LuminanceSteps : ChrominanceSteps, coefficients);
                    WriteBlock(bits, coefficients, previous[channel],
                        channel == 0 ? JpegTables.LuminanceDc : JpegTables.ChrominanceDc,
                        channel == 0 ? JpegTables.LuminanceAc : JpegTables.ChrominanceAc);
                    previous[channel] = coefficients[0];
                }
            }
        }
        bits.Flush();
    }

    /// <summary>Reads one channel, centred on zero; the last pixels are repeated beyond the edges.</summary>
    private static void ReadBlock(PixelImage image, int left, int top, int channel, Span<float> samples)
    {
        var pixels = image.Pixels.Span;
        for (var i = 0; i < samples.Length; i++)
        {
            var x = Math.Min(left + i % BlockSize, image.Width - 1);
            var y = Math.Min(top + i / BlockSize, image.Height - 1);
            var position = (y * image.Width + x) * image.Channels;
            samples[i] = image.Channels == 1 ? pixels[position] - 128 : FromRgb(channel, pixels[position], pixels[position + 1], pixels[position + 2]);
        }
    }

    private static float FromRgb(int channel, float r, float g, float b) => channel switch
    {
        0 => 0.299f * r + 0.587f * g + 0.114f * b - 128,
        1 => -0.168736f * r - 0.331264f * g + 0.5f * b,
        _ => 0.5f * r - 0.418688f * g - 0.081312f * b,
    };

    private static void WriteBlock(JpegBitWriter bits, ReadOnlySpan<int> coefficients, int previous, JpegHuffmanTable dc, JpegHuffmanTable ac)
    {
        WriteValue(bits, dc, 0, coefficients[0] - previous);
        var zeros = 0;
        for (var i = 1; i < coefficients.Length; i++)
        {
            if (coefficients[i] == 0)
            {
                zeros++;
                continue;
            }
            for (; zeros > 15; zeros -= 16) WriteCode(bits, ac, 0xF0);
            WriteValue(bits, ac, zeros, coefficients[i]);
            zeros = 0;
        }
        if (zeros > 0) WriteCode(bits, ac, 0x00);
    }

    private static void WriteValue(JpegBitWriter bits, JpegHuffmanTable table, int zeros, int value)
    {
        var size = 32 - BitOperations.LeadingZeroCount((uint)Math.Abs(value));
        WriteCode(bits, table, (zeros << 4) | size);
        if (size > 0) bits.Write(value > 0 ? value : value - 1, size);
    }

    private static void WriteCode(JpegBitWriter bits, JpegHuffmanTable table, int symbol)
    {
        var (code, length) = table.Codes[symbol];
        bits.Write(code, length);
    }
}
