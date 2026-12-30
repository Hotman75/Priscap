using System.Buffers.Binary;
using System.Text;

namespace PrinterApp.Documents.Pdf.Writing;

/// <summary>
/// A TrueType font whose only sign is a plain box. A text that is never seen needs no letters, whatever its
/// language: only the room they take. Readers pass over a sign that takes none.
/// </summary>
internal static class BoxFont
{
    /// <summary>For a font of size 1.</summary>
    public const double Advance = 0.5;

    /// <summary>The sign every code leads to. The first of a font stands for what is missing.</summary>
    public const ushort Sign = 1;

    private const ushort Units = 1000;
    private const ushort Width = (ushort)(Units * Advance);
    private const uint Checksum = 0xB1B0AFBA;

    public static byte[] Create()
    {
        // In the order of their names, as a font has to be.
        (string Name, byte[] Content)[] tables =
        [
            ("OS/2", Words(
                4, Width, 400, 5, 0, 650, 700, 0, 140, 650, 700, 0, 480, 50, 250, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
                0x2020, 0x2020, 0x40, 0, 0xFFFF, Units, 0, 0, Units, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0)),
            // No character leads to a sign by itself: the file that uses the font tells it.
            ("cmap", Words(0, 1, 3, 1, 0, 12, 4, 24, 0, 2, 2, 0, 0, 0xFFFF, 0, 0xFFFF, 1, 0)),
            // Its four corners, each told from the one before.
            ("glyf", Words(1, 0, 0, Width, Units, 3, 0, 0x0101, 0x0101, 0, 0, Width, 0, 0, Units, 0, unchecked((ushort)-Units))),
            ("head", Words(
                1, 0, 1, 0, 0, 0, 0x5F0F, 0x3CF5, 0x000B, Units, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, Width, Units, 0, 8, 2, 0, 0)),
            ("hhea", Words(1, 0, Units, 0, 0, Width, 0, 0, Width, 1, 0, 0, 0, 0, 0, 0, 0, 1)),
            ("hmtx", Words(Width, 0, 0)),
            ("loca", Words(0, 0, 17)),
            ("maxp", Words(1, 0, 2, 4, 1, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0)),
            ("name", Names("Box")),
            ("post", Words(3, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0)),
        ];
        var file = new List<byte>(Words(1, 0, (ushort)tables.Length, 128, 3, (ushort)(tables.Length * 16 - 128)));
        var at = file.Count + tables.Length * 16;
        foreach (var (name, content) in tables)
        {
            file.AddRange(Encoding.ASCII.GetBytes(name));
            file.AddRange(Number(Sum(content)));
            file.AddRange(Number((uint)at));
            file.AddRange(Number((uint)content.Length));
            at += Padded(content.Length);
        }
        var head = 0;
        foreach (var (name, content) in tables)
        {
            if (name == "head") head = file.Count;
            file.AddRange(content);
            file.AddRange(new byte[Padded(content.Length) - content.Length]);
        }
        byte[] font = [.. file];
        BinaryPrimitives.WriteUInt32BigEndian(font.AsSpan(head + 8), unchecked(Checksum - Sum(font)));
        return font;
    }

    private static byte[] Names(string family)
    {
        // Family, style, unique name, full name, name for a printer.
        (ushort Id, string Text)[] names = [(1, family), (2, "Regular"), (3, family), (4, family), (6, family)];
        List<byte> head = [.. Words(0, (ushort)names.Length, (ushort)(6 + names.Length * 12))];
        List<byte> texts = [];
        foreach (var (id, text) in names)
        {
            var bytes = Encoding.BigEndianUnicode.GetBytes(text);
            head.AddRange(Words(3, 1, 0x409, id, (ushort)bytes.Length, (ushort)texts.Count));
            texts.AddRange(bytes);
        }
        return [.. head, .. texts];
    }

    private static byte[] Words(params ReadOnlySpan<ushort> values)
    {
        var bytes = new byte[values.Length * 2];
        for (var i = 0; i < values.Length; i++) BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(i * 2), values[i]);
        return bytes;
    }

    private static byte[] Number(uint value)
    {
        var bytes = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(bytes, value);
        return bytes;
    }

    private static uint Sum(ReadOnlySpan<byte> content)
    {
        uint sum = 0;
        Span<byte> last = stackalloc byte[4];
        for (; content.Length >= 4; content = content[4..]) sum = unchecked(sum + BinaryPrimitives.ReadUInt32BigEndian(content));
        last.Clear();
        content.CopyTo(last);
        return unchecked(sum + BinaryPrimitives.ReadUInt32BigEndian(last));
    }

    private static int Padded(int length) => (length + 3) & ~3;
}
