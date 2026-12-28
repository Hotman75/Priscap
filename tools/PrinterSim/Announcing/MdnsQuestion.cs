using System.Buffers.Binary;
using System.Text;

namespace PrinterApp.PrinterSim.Announcing;

/// <summary>What another program asks. The simulator has its own reader, so that it cannot share a mistake with the app.</summary>
/// <param name="Raw">The question as received, to be repeated in the answer.</param>
internal sealed record MdnsQuestion(ushort Id, string Name, ushort Type, ReadOnlyMemory<byte> Raw)
{
    private const int HeaderLength = 12;

    /// <returns>The first question of a packet; null if there is none or if it is written in an unusual way.</returns>
    public static MdnsQuestion? Read(ReadOnlyMemory<byte> packet)
    {
        var data = packet.Span;
        if (data.Length < HeaderLength || (data[2] & 0x80) != 0 || BinaryPrimitives.ReadUInt16BigEndian(data[4..]) == 0) return null;
        var labels = new List<string>();
        var position = HeaderLength;
        while (position < data.Length && data[position] is var length and > 0)
        {
            if (length > 63 || position + 1 + length > data.Length) return null; // the first name has nothing to point to
            labels.Add(Encoding.UTF8.GetString(data.Slice(position + 1, length)));
            position += 1 + length;
        }
        var end = position + 5; // end of the name, type, class
        if (end > data.Length) return null;
        return new(
            BinaryPrimitives.ReadUInt16BigEndian(data),
            string.Join('.', labels),
            BinaryPrimitives.ReadUInt16BigEndian(data[(position + 1)..]),
            packet[HeaderLength..end]);
    }
}
