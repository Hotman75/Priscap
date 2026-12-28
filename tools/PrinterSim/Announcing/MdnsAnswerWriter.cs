using System.Buffers.Binary;
using System.Text;

namespace PrinterApp.PrinterSim.Announcing;

/// <summary>Writes one answer. Names are compressed, as real printers do.</summary>
internal sealed class MdnsAnswerWriter
{
    private const ushort Internet = 1;
    private const uint Ttl = 10; // the most allowed for an answer to a port other than 5353

    private readonly List<byte> _bytes = [];
    private readonly Dictionary<string, int> _positions = new(StringComparer.OrdinalIgnoreCase);
    private ushort _count;

    public MdnsAnswerWriter(MdnsQuestion question)
    {
        UInt16(question.Id);
        UInt16(0x8400); // an answer, from the owner of the name
        UInt16(1);
        for (var i = 0; i < 3; i++) UInt16(0); // the first of these is filled in at the end
        _bytes.AddRange(question.Raw.Span);
    }

    public void Pointer(IReadOnlyList<string> name, IReadOnlyList<string> target) =>
        Record(name, MdnsZone.Pointer, () => Name(target));

    public void Service(IReadOnlyList<string> name, int port, IReadOnlyList<string> host) => Record(name, MdnsZone.Service, () =>
    {
        UInt16(0);
        UInt16(0);
        UInt16(checked((ushort)port));
        Name(host);
    });

    public void Text(IReadOnlyList<string> name, IReadOnlyDictionary<string, string> pairs) => Record(name, MdnsZone.Text, () =>
    {
        if (pairs.Count == 0) _bytes.Add(0);
        foreach (var (key, value) in pairs) Block($"{key}={value}", maximum: 255);
    });

    public void Address(IReadOnlyList<string> name, byte[] address) => Record(name, MdnsZone.Address, () => _bytes.AddRange(address));

    public byte[] Finish()
    {
        var packet = _bytes.ToArray();
        BinaryPrimitives.WriteUInt16BigEndian(packet.AsSpan(6), _count);
        return packet;
    }

    private void Record(IReadOnlyList<string> name, ushort type, Action content)
    {
        _count++;
        Name(name);
        UInt16(type);
        UInt16(Internet);
        UInt16((ushort)(Ttl >> 16));
        UInt16((ushort)Ttl);
        var start = _bytes.Count;
        UInt16(0);
        content();
        var length = checked((ushort)(_bytes.Count - start - 2));
        (_bytes[start], _bytes[start + 1]) = ((byte)(length >> 8), (byte)length);
    }

    private void Name(IReadOnlyList<string> labels)
    {
        for (var i = 0; i < labels.Count; i++)
        {
            var rest = string.Join('\0', labels.Skip(i)); // a label may contain a dot
            if (_positions.TryGetValue(rest, out var known))
            {
                UInt16((ushort)(0xC000 | known));
                return;
            }
            if (_bytes.Count < 0x4000) _positions[rest] = _bytes.Count;
            Block(labels[i], maximum: 63);
        }
        _bytes.Add(0);
    }

    private void Block(string text, int maximum)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        if (bytes.Length > maximum) throw new ArgumentException("A name or a text is too long to be announced.");
        _bytes.Add((byte)bytes.Length);
        _bytes.AddRange(bytes);
    }

    private void UInt16(ushort value)
    {
        _bytes.Add((byte)(value >> 8));
        _bytes.Add((byte)value);
    }
}
