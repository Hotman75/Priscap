using System.Buffers.Binary;
using System.Text;
using PrinterApp.Ipp.Wire;

namespace PrinterApp.Recorder;

/// <summary>Gives the new bytes of a value.</summary>
/// <param name="name">Of the attribute, even for a member of a collection.</param>
internal delegate ReadOnlySpan<byte> IppValueChange(string name, IppTag tag, ReadOnlySpan<byte> value);

/// <summary>
/// Changes the values of an IPP message in the bytes themselves: decoding the message and writing it
/// again would lose the oddities that a recording is meant to keep.
/// </summary>
internal static class IppValues
{
    private const int HeaderLength = 8;

    /// <summary>The lengths follow, the rest is copied.</summary>
    /// <exception cref="IppFormatException">The message is damaged.</exception>
    public static byte[] Rewrite(ReadOnlySpan<byte> message, IppValueChange change)
    {
        IppReader.Read(message.ToArray()); // refuses a damaged message
        using var output = new MemoryStream();
        output.Write(message[..HeaderLength]);
        var name = "";
        var position = HeaderLength;
        while (true)
        {
            var tag = message[position++];
            output.WriteByte(tag);
            if (tag == (byte)IppTag.EndOfAttributes) break;
            if (tag < 0x10) continue;
            var attribute = Block(message, ref position);
            if (attribute.Length > 0) name = Encoding.UTF8.GetString(attribute);
            WriteBlock(output, attribute);
            WriteBlock(output, change(name, (IppTag)tag, Block(message, ref position)));
        }
        output.Write(message[position..]);
        return output.ToArray();
    }

    public static ReadOnlySpan<byte> Block(ReadOnlySpan<byte> data, ref int position)
    {
        var length = BinaryPrimitives.ReadUInt16BigEndian(data[position..]);
        var block = data.Slice(position + 2, length);
        position += 2 + length;
        return block;
    }

    public static void WriteBlock(MemoryStream output, ReadOnlySpan<byte> block)
    {
        Span<byte> length = stackalloc byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(length, checked((ushort)block.Length));
        output.Write(length);
        output.Write(block);
    }
}
