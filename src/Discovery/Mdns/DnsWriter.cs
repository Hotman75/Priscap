using System.Buffers;
using System.Buffers.Binary;
using System.Net.Sockets;

namespace PrinterApp.Discovery.Mdns;

/// <summary>Writes a message, without compressing the names.</summary>
public static class DnsWriter
{
    private const ushort Internet = 1, AuthoritativeResponse = 0x8400;

    public static byte[] Write(DnsMessage message)
    {
        var output = new ArrayBufferWriter<byte>();
        UInt16(output, message.Id);
        UInt16(output, message.IsResponse ? AuthoritativeResponse : (ushort)0);
        UInt16(output, checked((ushort)message.Questions.Count));
        UInt16(output, checked((ushort)message.Records.Count));
        UInt16(output, 0);
        UInt16(output, 0);
        foreach (var question in message.Questions)
        {
            Name(output, question.Name);
            UInt16(output, (ushort)question.Type);
            UInt16(output, Internet);
        }
        foreach (var record in message.Records)
        {
            Name(output, record.Name);
            UInt16(output, (ushort)record.Type);
            UInt16(output, Internet);
            BinaryPrimitives.WriteUInt32BigEndian(output.GetSpan(4), record.Ttl);
            output.Advance(4);
            var content = Content(record.Data);
            UInt16(output, checked((ushort)content.Length));
            output.Write(content);
        }
        return output.WrittenSpan.ToArray();
    }

    private static ReadOnlySpan<byte> Content(DnsData data)
    {
        var output = new ArrayBufferWriter<byte>();
        switch (data)
        {
            case DnsPointer pointer:
                Name(output, pointer.Target);
                break;
            case DnsService service:
                UInt16(output, service.Priority);
                UInt16(output, service.Weight);
                UInt16(output, service.Port);
                Name(output, service.Target);
                break;
            case DnsText { Strings.Count: 0 }:
                output.Write<byte>([0]); // a text record is never empty
                break;
            case DnsText text:
                foreach (var item in text.Strings) Block(output, item.Span, maximum: 255);
                break;
            case DnsAddress { Address.AddressFamily: AddressFamily.InterNetwork or AddressFamily.InterNetworkV6 } address:
                output.Write(address.Address.GetAddressBytes());
                break;
            default:
                throw new ArgumentException("This content cannot be written.", nameof(data));
        }
        return output.WrittenSpan;
    }

    private static void Name(ArrayBufferWriter<byte> output, DnsName name)
    {
        foreach (var label in name.Labels)
        {
            if (label.Length == 0) throw new ArgumentException("A label is empty.", nameof(name));
            Block(output, DnsLabel.Write(label), maximum: 63);
        }
        output.Write<byte>([0]);
    }

    private static void Block(ArrayBufferWriter<byte> output, ReadOnlySpan<byte> bytes, int maximum)
    {
        if (bytes.Length > maximum) throw new ArgumentException("A label or a text is too long.");
        output.Write<byte>([(byte)bytes.Length]);
        output.Write(bytes);
    }

    private static void UInt16(ArrayBufferWriter<byte> output, ushort value)
    {
        BinaryPrimitives.WriteUInt16BigEndian(output.GetSpan(2), value);
        output.Advance(2);
    }
}
