using System.Buffers;
using System.Buffers.Binary;
using System.Text;

namespace PrinterApp.Ipp.Wire;

/// <summary>Writes a message (RFC 8010).</summary>
public static class IppWriter
{
    /// <summary>The whole message, document included.</summary>
    public static byte[] Write(IppMessage message)
    {
        var output = new ArrayBufferWriter<byte>();
        WriteHead(message, output);
        output.Write(message.Document.Span);
        return output.WrittenSpan.ToArray();
    }

    /// <summary>Everything but the document, which can then be streamed.</summary>
    public static void WriteHead(IppMessage message, IBufferWriter<byte> output)
    {
        output.Write([message.Version.Major, message.Version.Minor]);
        WriteUInt16(output, message.Code);
        BinaryPrimitives.WriteInt32BigEndian(output.GetSpan(4), message.RequestId);
        output.Advance(4);
        foreach (var group in message.Groups)
        {
            output.Write([(byte)group.Tag]);
            foreach (var attribute in group.Attributes) WriteValues(output, attribute.Name, attribute.Values);
        }
        output.Write([(byte)IppTag.EndOfAttributes]);
    }

    private static void WriteValues(IBufferWriter<byte> output, string name, IReadOnlyList<IppValue> values)
    {
        foreach (var value in values)
        {
            WriteItem(output, value.Tag, name, value.Raw.Span);
            name = ""; // the following values belong to the same attribute
            if (value.Members is null) continue;
            foreach (var member in value.Members)
            {
                WriteItem(output, IppTag.MemberName, "", Encoding.UTF8.GetBytes(member.Name));
                WriteValues(output, "", member.Values);
            }
            WriteItem(output, IppTag.EndCollection, "", []);
        }
    }

    private static void WriteItem(IBufferWriter<byte> output, IppTag tag, string name, ReadOnlySpan<byte> raw)
    {
        output.Write([(byte)tag]);
        WriteBlock(output, Encoding.UTF8.GetBytes(name));
        WriteBlock(output, raw);
    }

    private static void WriteBlock(IBufferWriter<byte> output, ReadOnlySpan<byte> bytes)
    {
        WriteUInt16(output, checked((ushort)bytes.Length));
        output.Write(bytes);
    }

    private static void WriteUInt16(IBufferWriter<byte> output, ushort value)
    {
        BinaryPrimitives.WriteUInt16BigEndian(output.GetSpan(2), value);
        output.Advance(2);
    }
}
