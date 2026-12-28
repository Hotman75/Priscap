using System.Buffers.Binary;
using System.Net;

namespace PrinterApp.Discovery.Mdns;

/// <summary>Reads a message (RFC 1035). Anything malformed throws <see cref="DnsFormatException"/>.</summary>
public static class DnsReader
{
    private const int HeaderLength = 12, MaximumNameLength = 255;
    private const ushort Internet = 1, ClassMask = 0x7FFF; // the high bit of the class has another use in mDNS
    private const ushort ResponseFlag = 0x8000, OperationAndErrorMask = 0x780F;

    public static DnsMessage Read(ReadOnlyMemory<byte> data)
    {
        if (data.Length is < HeaderLength or > DnsMessage.MaximumLength) throw new DnsFormatException("The length is out of bounds.");
        var cursor = new Cursor(data);
        var id = cursor.UInt16();
        var flags = cursor.UInt16();
        if ((flags & OperationAndErrorMask) != 0) throw new DnsFormatException("Neither a plain question nor a plain answer.");
        var questionCount = cursor.UInt16();
        var recordCount = cursor.UInt16() + cursor.UInt16() + cursor.UInt16();

        var questions = new List<DnsQuestion>();
        for (var i = 0; i < questionCount; i++)
        {
            var name = cursor.Name();
            var type = (DnsRecordType)cursor.UInt16();
            if ((cursor.UInt16() & ClassMask) == Internet) questions.Add(new(name, type));
        }
        var records = new List<DnsRecord>();
        for (var i = 0; i < recordCount; i++)
        {
            if (ReadRecord(ref cursor) is { } record) records.Add(record);
        }
        return new(id, (flags & ResponseFlag) != 0, questions, records);
    }

    private static DnsRecord? ReadRecord(ref Cursor cursor)
    {
        var name = cursor.Name();
        var type = (DnsRecordType)cursor.UInt16();
        var isInternet = (cursor.UInt16() & ClassMask) == Internet;
        var ttl = cursor.UInt32();
        int length = cursor.UInt16();
        var end = cursor.Position + length;
        if (!isInternet)
        {
            cursor.Take(length);
            return null;
        }
        DnsData content = type switch
        {
            DnsRecordType.Ptr => new DnsPointer(cursor.Name()),
            DnsRecordType.Srv => new DnsService(cursor.UInt16(), cursor.UInt16(), cursor.UInt16(), cursor.Name()),
            DnsRecordType.Txt => new DnsText(ReadStrings(cursor.Take(length))),
            DnsRecordType.A when length == 4 => new DnsAddress(new IPAddress(cursor.Take(length).Span)),
            DnsRecordType.Aaaa when length == 16 => new DnsAddress(new IPAddress(cursor.Take(length).Span)),
            DnsRecordType.A or DnsRecordType.Aaaa => throw new DnsFormatException("An address has a wrong length."),
            _ => Skip(ref cursor, length),
        };
        return cursor.Position == end ? new(name, type, ttl, content) : throw new DnsFormatException("A record has a wrong length.");
    }

    private static DnsUnknown Skip(ref Cursor cursor, int length)
    {
        cursor.Take(length);
        return new();
    }

    private static List<ReadOnlyMemory<byte>> ReadStrings(ReadOnlyMemory<byte> data)
    {
        var strings = new List<ReadOnlyMemory<byte>>();
        while (data.Length > 0)
        {
            int length = data.Span[0];
            if (length >= data.Length) throw new DnsFormatException("A text is truncated.");
            if (length > 0) strings.Add(data.Slice(1, length));
            data = data[(length + 1)..];
        }
        return strings;
    }

    private struct Cursor(ReadOnlyMemory<byte> data)
    {
        public int Position { get; private set; }

        public ushort UInt16() => BinaryPrimitives.ReadUInt16BigEndian(Take(2).Span);

        public uint UInt32() => BinaryPrimitives.ReadUInt32BigEndian(Take(4).Span);

        public ReadOnlyMemory<byte> Take(int length)
        {
            if (length > data.Length - Position) throw new DnsFormatException("The message is truncated.");
            var taken = data.Slice(Position, length);
            Position += length;
            return taken;
        }

        /// <summary>
        /// A name may end with a pointer to an earlier one. Each jump must land before the
        /// place where the current part began, so reading always ends.
        /// </summary>
        public DnsName Name()
        {
            var labels = new List<string>();
            int? afterPointer = null;
            var (partStart, total) = (Position, 1);
            while (true)
            {
                int length = Take(1).Span[0];
                if (length == 0) break;
                if (length >= 0xC0)
                {
                    var target = ((length & 0x3F) << 8) | Take(1).Span[0];
                    afterPointer ??= Position;
                    if (target >= partStart) throw new DnsFormatException("A name points forward.");
                    Position = partStart = target;
                    continue;
                }
                if (length > 63) throw new DnsFormatException("Unknown kind of label.");
                total += length + 1;
                if (total > MaximumNameLength) throw new DnsFormatException("A name is too long.");
                labels.Add(DnsLabel.Read(Take(length).Span));
            }
            Position = afterPointer ?? Position;
            return new(labels);
        }
    }
}
