using System.Buffers.Binary;
using System.Text;

namespace PrinterApp.Documents.Tests.Making;

/// <summary>A TrueType font made of squares, 5 wide and 7 high: free of rights, and the same on every computer.</summary>
internal static class TestFont
{
    private const int Square = 100;
    private const int Advance = 600;
    private const int UnitsPerEm = 1000;

    private static readonly SortedDictionary<char, string> Letters = new()
    {
        [' '] = "",
        ['0'] = "01110 10001 10011 10101 11001 10001 01110",
        ['1'] = "00100 01100 00100 00100 00100 00100 01110",
        ['2'] = "01110 10001 00001 00110 01000 10000 11111",
        ['3'] = "11110 00001 00001 01110 00001 00001 11110",
        ['7'] = "11111 00001 00010 00100 00100 00100 00100",
        ['8'] = "01110 10001 10001 01110 10001 10001 01110",
        ['9'] = "01110 10001 10001 01111 00001 00001 01110",
        ['A'] = "01110 10001 10001 11111 10001 10001 10001",
        ['D'] = "11110 10001 10001 10001 10001 10001 11110",
        ['E'] = "11111 10000 10000 11110 10000 10000 11111",
        ['F'] = "11111 10000 10000 11110 10000 10000 10000",
        ['G'] = "01110 10001 10000 10111 10001 10001 01110",
        ['I'] = "01110 00100 00100 00100 00100 00100 01110",
        ['L'] = "10000 10000 10000 10000 10000 10000 11111",
        ['M'] = "10001 11011 10101 10101 10001 10001 10001",
        ['N'] = "10001 11001 10101 10011 10001 10001 10001",
        ['O'] = "01110 10001 10001 10001 10001 10001 01110",
        ['P'] = "11110 10001 10001 11110 10000 10000 10000",
        ['R'] = "11110 10001 10001 11110 10100 10010 10001",
        ['S'] = "01111 10000 10000 01110 00001 00001 11110",
        ['T'] = "11111 00100 00100 00100 00100 00100 00100",
        ['W'] = "10001 10001 10001 10101 10101 11011 10001",
    };

    /// <returns>The number of the font object.</returns>
    public static int AddTo(PdfBuilder pdf)
    {
        var file = Build();
        var embedded = pdf.AddStream($"/Length1 {file.Length}", file);
        var descriptor = pdf.Add(
            $"<< /Type /FontDescriptor /FontName /AAAAAA+Squares /Flags 32 /FontBBox [0 0 600 700] /ItalicAngle 0 /Ascent 700 /Descent 0 /CapHeight 700 /StemV 100 /FontFile2 {embedded} 0 R >>");
        var widths = string.Join(' ', Enumerable.Repeat(Advance, 'Z' - ' ' + 1));
        return pdf.Add(
            $"<< /Type /Font /Subtype /TrueType /BaseFont /AAAAAA+Squares /Encoding /WinAnsiEncoding /FirstChar 32 /LastChar 90 /Widths [{widths}] /FontDescriptor {descriptor} 0 R >>");
    }

    private static byte[] Build()
    {
        byte[][] glyphs = [[], .. Letters.Values.Select(Glyph)];
        var offsets = new List<int> { 0 };
        foreach (var glyph in glyphs) offsets.Add(offsets[^1] + glyph.Length);
        var mostSquares = Letters.Values.Max(l => l.Count(c => c == '1'));
        var tables = new SortedDictionary<string, byte[]>(StringComparer.Ordinal)
        {
            ["cmap"] = Map(),
            ["glyf"] = [.. glyphs.SelectMany(g => g)],
            ["head"] = Words(1, 0, 1, 0, 0, 0, 0x5F0F, 0x3CF5, 3, UnitsPerEm, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 600, 700, 0, 8, 2, 1, 0),
            ["hhea"] = Words(1, 0, 700, 0, 0, Advance, 0, 0, 600, 1, 0, 0, 0, 0, 0, 0, 0, glyphs.Length),
            ["hmtx"] = Words([.. glyphs.SelectMany(_ => new[] { Advance, 0 })]),
            ["loca"] = Words([.. offsets.SelectMany(o => new[] { o >> 16, o & 0xFFFF })]),
            ["maxp"] = Words(1, 0, glyphs.Length, mostSquares * 4, mostSquares, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0),
            ["post"] = Words(3, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
        };
        var directory = new List<byte>(Words(1, 0, tables.Count, 128, 3, tables.Count * 16 - 128));
        var body = new List<byte>();
        foreach (var (name, table) in tables)
        {
            var offset = 12 + tables.Count * 16 + body.Count;
            directory.AddRange([.. Encoding.ASCII.GetBytes(name), .. Words(0, 0, offset >> 16, offset & 0xFFFF, table.Length >> 16, table.Length & 0xFFFF)]);
            body.AddRange([.. table, .. new byte[-table.Length & 3]]);
        }
        return [.. directory, .. body];
    }

    /// <summary>One closed outline per square.</summary>
    private static byte[] Glyph(string rows)
    {
        var lines = rows.Split(' ');
        var squares = (from y in Enumerable.Range(0, lines.Length) from x in Enumerable.Range(0, lines[y].Length) where lines[y][x] == '1' select (X: x * Square + 50, Y: (6 - y) * Square)).ToArray();
        if (squares.Length == 0) return [];
        List<int> horizontal = [], vertical = [];
        var (lastX, lastY) = (0, 0);
        foreach (var (x, y) in squares)
            foreach (var (px, py) in new[] { (x, y), (x, y + Square), (x + Square, y + Square), (x + Square, y) })
            {
                horizontal.Add(px - lastX);
                vertical.Add(py - lastY);
                (lastX, lastY) = (px, py);
            }
        byte[] glyph =
        [
            .. Words(squares.Length, 50, 0, 550, 700),
            .. Words([.. squares.Select((_, i) => i * 4 + 3)]),
            .. Words(0),
            .. Enumerable.Repeat((byte)1, squares.Length * 4),
            .. Words([.. horizontal]),
            .. Words([.. vertical]),
        ];
        return [.. glyph, .. new byte[-glyph.Length & 3]];
    }

    /// <summary>Format 4, one segment per letter.</summary>
    private static byte[] Map()
    {
        var letters = Letters.Keys.ToArray();
        var segments = letters.Length + 1;
        var ends = letters.Select(l => (int)l).Append(0xFFFF).ToArray();
        var deltas = letters.Select((l, i) => i + 1 - l).Append(1).ToArray();
        var power = 1 << (int)Math.Log2(segments);
        return Words([
            0, 1, 3, 1, 0, 12,
            4, 16 + segments * 8, 0, segments * 2, power * 2, (int)Math.Log2(power), (segments - power) * 2,
            .. ends, 0, .. ends, .. deltas, .. new int[segments]]);
    }

    private static byte[] Words(params int[] values)
    {
        var bytes = new byte[values.Length * 2];
        for (var i = 0; i < values.Length; i++) BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(i * 2), (ushort)values[i]);
        return bytes;
    }
}
