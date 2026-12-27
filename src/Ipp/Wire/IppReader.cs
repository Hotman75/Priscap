using System.Buffers.Binary;
using System.Text;

namespace PrinterApp.Ipp.Wire;

/// <summary>Reads a message (RFC 8010). Anything malformed throws <see cref="IppFormatException"/>.</summary>
public static class IppReader
{
    private const int HeaderLength = 8;
    private const int MaximumDepth = 8;

    /// <summary>Version, code and number: readable even when the rest of the message is damaged.</summary>
    public static (IppVersion Version, ushort Code, int RequestId) ReadHeader(ReadOnlySpan<byte> data)
    {
        if (data.Length < HeaderLength) throw new IppFormatException("The message is too short.");
        return (new(data[0], data[1]), BinaryPrimitives.ReadUInt16BigEndian(data[2..]), BinaryPrimitives.ReadInt32BigEndian(data[4..]));
    }

    public static IppMessage Read(ReadOnlyMemory<byte> data)
    {
        var (version, code, requestId) = ReadHeader(data.Span);
        var cursor = new Cursor(data, HeaderLength);
        var groups = new List<IppGroup>();
        string? name = null;
        List<IppValue> values = [];

        void EndAttribute()
        {
            if (name is not null) groups[^1].Attributes.Add(name, values);
            (name, values) = (null, []);
        }

        while (true)
        {
            var tag = cursor.Tag();
            if ((byte)tag < 0x10)
            {
                EndAttribute();
                if (tag == IppTag.EndOfAttributes) break;
                groups.Add(new(tag, new()));
                continue;
            }
            if (groups.Count == 0) throw new IppFormatException("An attribute is outside any group.");
            var newName = cursor.Text();
            if (newName.Length > 0)
            {
                EndAttribute();
                name = newName;
            }
            else if (name is null) throw new IppFormatException("An additional value has no attribute.");
            values.Add(ReadValue(ref cursor, tag, depth: 0));
        }
        return new(version, code, requestId, groups) { Document = cursor.Rest() };
    }

    private static IppValue ReadValue(ref Cursor cursor, IppTag tag, int depth)
    {
        var raw = cursor.Block();
        if (tag is IppTag.EndCollection or IppTag.MemberName) throw new IppFormatException("A collection mark is outside a collection.");
        return tag == IppTag.Collection ? IppValue.Collection(ReadMembers(ref cursor, depth + 1)) : IppValue.FromRaw(tag, raw);
    }

    private static IppAttributes ReadMembers(ref Cursor cursor, int depth)
    {
        if (depth > MaximumDepth) throw new IppFormatException("Collections are nested too deeply.");
        var members = new IppAttributes();
        string? name = null;
        List<IppValue> values = [];
        while (true)
        {
            var tag = cursor.Tag();
            if ((byte)tag < 0x10) throw new IppFormatException("A collection is not closed.");
            cursor.Block(); // always empty inside a collection
            if (tag is IppTag.EndCollection or IppTag.MemberName)
            {
                if (name is not null && values.Count == 0) throw new IppFormatException("A collection member has no value.");
                if (name is not null) members.Add(name, values);
                var next = cursor.Text();
                if (tag == IppTag.EndCollection) return members;
                (name, values) = (next, []);
            }
            else if (name is null) throw new IppFormatException("A collection value has no member name.");
            else values.Add(ReadValue(ref cursor, tag, depth));
        }
    }

    private struct Cursor(ReadOnlyMemory<byte> data, int position)
    {
        public IppTag Tag() => (IppTag)Take(1).Span[0];

        public ReadOnlyMemory<byte> Block() => Take(BinaryPrimitives.ReadUInt16BigEndian(Take(2).Span));

        public string Text() => Encoding.UTF8.GetString(Block().Span);

        public readonly ReadOnlyMemory<byte> Rest() => data[position..];

        private ReadOnlyMemory<byte> Take(int length)
        {
            if (length > data.Length - position) throw new IppFormatException("The message is truncated.");
            var taken = data.Slice(position, length);
            position += length;
            return taken;
        }
    }
}
