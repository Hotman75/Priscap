using System.Buffers.Binary;
using System.Text;
using PrinterApp.PrinterSim.Imaging;

namespace PrinterApp.PrinterSim.Tests;

/// <summary>Writes PWG Raster (PWG 5102.4), apart from the decoder so that they cannot share a mistake.</summary>
internal static class PwgEncoder
{
    private const int HeaderLength = 1796, Dpi = 300;

    public static byte[] Encode(params PixelImage[] pages)
    {
        using var output = new MemoryStream();
        output.Write("RaS2"u8);
        foreach (var page in pages)
        {
            output.Write(Header(page, pages.Length));
            WriteLines(output, page);
        }
        return output.ToArray();
    }

    private static byte[] Header(PixelImage page, int pageCount)
    {
        var header = new byte[HeaderLength];
        Text(0, "PwgRaster");
        Text(1732, "iso_a4_210x297mm");
        Number(276, Dpi);
        Number(280, Dpi);
        Number(352, 595); // page size in points
        Number(356, 841);
        Number(372, page.Width);
        Number(376, page.Height);
        Number(384, 8); // bits per colour
        Number(388, 8 * page.Channels); // bits per pixel
        Number(392, page.Width * page.Channels); // bytes per line
        Number(400, page.Channels == 1 ? 18 : 19); // sGray or sRGB
        Number(420, page.Channels);
        Number(452, pageCount);
        Number(456, 1);
        Number(460, 1);
        Number(480, 0xFFFFFF);
        return header;

        void Text(int position, string value) => Encoding.ASCII.GetBytes(value, header.AsSpan(position));
        void Number(int position, int value) => BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(position), value);
    }

    private static void WriteLines(MemoryStream output, PixelImage page)
    {
        var stride = page.Width * page.Channels;
        for (int y = 0, repeat; y < page.Height; y += repeat)
        {
            var line = Line(y);
            repeat = 1;
            while (repeat < 256 && y + repeat < page.Height && Line(y + repeat).SequenceEqual(line)) repeat++;
            output.WriteByte((byte)(repeat - 1));
            Pack(output, line, page.Channels);
        }

        ReadOnlySpan<byte> Line(int y) => page.Pixels.Span.Slice(y * stride, stride);
    }

    /// <summary>Runs of 2 to 128 equal pixels, and groups of up to 128 different ones.</summary>
    private static void Pack(MemoryStream output, ReadOnlySpan<byte> line, int size)
    {
        var count = line.Length / size;
        for (var x = 0; x < count;)
        {
            var run = 1;
            while (run < 128 && x + run < count && Same(line, x, x + run, size)) run++;
            if (run > 1)
            {
                output.WriteByte((byte)(run - 1));
                output.Write(line.Slice(x * size, size));
                x += run;
                continue;
            }
            var different = 1;
            while (different < 128 && x + different < count
                && (x + different + 1 == count || !Same(line, x + different, x + different + 1, size))) different++;
            output.WriteByte((byte)(different == 1 ? 0 : 257 - different));
            output.Write(line.Slice(x * size, different * size));
            x += different;
        }
    }

    private static bool Same(ReadOnlySpan<byte> line, int a, int b, int size) => line.Slice(a * size, size).SequenceEqual(line.Slice(b * size, size));
}
