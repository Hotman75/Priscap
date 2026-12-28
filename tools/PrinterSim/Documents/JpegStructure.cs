using System.Buffers.Binary;

namespace PrinterApp.PrinterSim.Documents;

/// <summary>Checks that a JPEG file is complete, from its markers. The pixels are not decoded.</summary>
internal static class JpegStructure
{
    private const byte StartOfScan = 0xDA, EndOfImage = 0xD9;

    public static void Check(ReadOnlySpan<byte> data)
    {
        var position = 2;
        var hasFrame = false;
        var hasScan = false;
        while (true)
        {
            if (position + 2 > data.Length || data[position] != 0xFF) throw Broken();
            var marker = data[position + 1];
            if (marker == 0xFF)
            {
                position++; // padding
                continue;
            }
            if (marker == EndOfImage) break;
            position += 2;
            if (position + 2 > data.Length) throw Broken();
            var length = BinaryPrimitives.ReadUInt16BigEndian(data[position..]);
            if (length < 2 || length > data.Length - position) throw Broken();
            // Frames are C0 to CF, apart from the tables C4, C8 and CC.
            if (marker is >= 0xC0 and <= 0xCF and not (0xC4 or 0xC8 or 0xCC))
                hasFrame = length >= 8 && BinaryPrimitives.ReadUInt16BigEndian(data[(position + 5)..]) > 0;
            position += length;
            if (marker != StartOfScan) continue;
            hasScan = true;
            position = EndOfCompressedData(data, position);
        }
        if (!hasFrame || !hasScan) throw Broken();
    }

    private static int EndOfCompressedData(ReadOnlySpan<byte> data, int position)
    {
        for (; position + 1 < data.Length; position++)
        {
            // FF 00 is a plain FF, and D0 to D7 are restart marks inside the data.
            if (data[position] == 0xFF && data[position + 1] is not (0x00 or (>= 0xD0 and <= 0xD7))) return position;
        }
        throw Broken();
    }

    private static InvalidDocumentException Broken() => new("The JPEG file is damaged.");
}
