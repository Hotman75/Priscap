using System.Buffers.Binary;
using System.Text;

namespace PrinterApp.Documents.Pdf.Writing.Archive;

/// <summary>
/// What the numbers of a picture mean as colors, for whoever opens the file in a long time: those of sRGB, as every
/// screen and scanner has them. Written here, as the usual profile is not ours to give.
/// </summary>
internal static class ColorProfile
{
    private const int HeaderLength = 128;
    private const int CurvePoints = 1024;

    /// <summary>The white that profiles count from.</summary>
    private static readonly double[] _white = [0.9642, 1, 0.8249];

    /// <summary>An ICC profile, version 2: the oldest is the best known.</summary>
    public static byte[] Create()
    {
        var curve = Curve();
        // The three primaries, brought from the white of a screen to that of a profile.
        (string Name, byte[] Content)[] tags =
        [
            ("desc", Description("sRGB")),
            ("cprt", [.. Head("text"), .. "No copyright, use freely\0"u8]),
            ("wtpt", Color(_white)),
            ("rXYZ", Color(0.4360747, 0.2225045, 0.0139322)),
            ("gXYZ", Color(0.3850649, 0.7168786, 0.0971045)),
            ("bXYZ", Color(0.1430804, 0.0606169, 0.7141733)),
            ("rTRC", curve),
            ("gTRC", curve),
            ("bTRC", curve),
        ];
        List<byte> table = [.. Number(tags.Length)];
        List<byte> contents = [];
        var places = new Dictionary<byte[], int>();
        foreach (var (name, content) in tags)
        {
            if (!places.TryGetValue(content, out var at))
            {
                places[content] = at = HeaderLength + 4 + tags.Length * 12 + contents.Count;
                contents.AddRange(content);
                contents.AddRange(new byte[-content.Length & 3]);
            }
            table.AddRange([.. Encoding.ASCII.GetBytes(name), .. Number(at), .. Number(content.Length)]);
        }
        return [.. Header(HeaderLength + table.Count + contents.Count), .. table, .. contents];
    }

    private static byte[] Header(int length)
    {
        var header = new byte[HeaderLength];
        Number(length).CopyTo(header, 0);
        // Version 2.1, for a screen, from red, green and blue.
        Number(0x02100000).CopyTo(header, 8);
        "mntrRGB XYZ "u8.CopyTo(header.AsSpan(12));
        // The day it was drawn up: the 30th of December 2026.
        ReadOnlySpan<byte> day = [2026 >> 8, 2026 & 0xFF, 0, 12, 0, 30];
        day.CopyTo(header.AsSpan(24));
        "acsp"u8.CopyTo(header.AsSpan(36));
        for (var i = 0; i < 3; i++) Fixed(_white[i]).CopyTo(header, 68 + i * 4);
        return header;
    }

    private static byte[] Description(string text) =>
    [
        .. Head("desc"), .. Number(text.Length + 1), .. Encoding.ASCII.GetBytes(text), 0,
        // The same in two older ways, left empty.
        .. new byte[4 + 4 + 2 + 1 + 67],
    ];

    /// <summary>From what is stored to the light it gives.</summary>
    private static byte[] Curve()
    {
        var points = new byte[CurvePoints * 2];
        for (var i = 0; i < CurvePoints; i++)
        {
            var stored = i / (CurvePoints - 1.0);
            var light = stored <= 0.04045 ? stored / 12.92 : Math.Pow((stored + 0.055) / 1.055, 2.4);
            BinaryPrimitives.WriteUInt16BigEndian(points.AsSpan(i * 2), (ushort)Math.Round(light * ushort.MaxValue));
        }
        return [.. Head("curv"), .. Number(CurvePoints), .. points];
    }

    private static byte[] Color(params double[] xyz) => [.. Head("XYZ "), .. xyz.SelectMany(Fixed)];

    private static byte[] Head(string kind) => [.. Encoding.ASCII.GetBytes(kind), 0, 0, 0, 0];

    private static byte[] Fixed(double value) => Number((int)Math.Round(value * 65536));

    private static byte[] Number(int value)
    {
        var bytes = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(bytes, value);
        return bytes;
    }
}
