using System.Buffers.Binary;
using System.IO.Compression;

namespace PrinterApp.Imaging;

/// <summary>
/// Writes the pages of one TIFF file, one after the other, in gray or in color, without any loss. Without a
/// color profile: they are read as sRGB. The output is never read nor moved back: each page is preceded by its own
/// directory, which tells where the next one starts. The compression is Deflate, which came after TIFF 6.0 in a
/// supplement by Adobe: Windows and the usual readers know it.
/// </summary>
/// <param name="output">Left open.</param>
/// <param name="pageCount">How many times <see cref="Add"/> will be called.</param>
public sealed class TiffEncoder(Stream output, int pageCount)
{
    private const int EntryCount = 14, EntrySize = 12, HeaderSize = 8;

    /// <summary>Of a strip before it is compressed. Readers load a strip as a whole.</summary>
    private const int StripBytes = 1 << 18;

    private const ushort Short = 3, Long = 4, Rational = 5;

    private readonly int _pageCount = pageCount > 0 ? pageCount : throw new ArgumentOutOfRangeException(nameof(pageCount));
    private int _page;
    private long _position;

    /// <summary>Positions are written on 32 bits. Smaller in tests only.</summary>
    internal long LargestFile { get; init; } = uint.MaxValue;

    /// <param name="resolution">In pixels per inch.</param>
    /// <exception cref="TiffTooLargeException"/>
    public void Add(PixelImage image, double resolution, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(image);
        if (!(resolution > 0 && resolution <= ushort.MaxValue)) throw new ArgumentOutOfRangeException(nameof(resolution));
        if (_page == _pageCount) throw new InvalidOperationException("Every page was already written.");

        var rows = Math.Clamp(StripBytes / image.BytesPerLine, 1, image.Height);
        var strips = Compress(image, rows, cancellation);
        if (_page == 0) WriteHeader();
        var directory = Describe(image, resolution, rows, strips);
        output.Write(directory);
        _position += directory.Length;
        foreach (var strip in strips)
        {
            cancellation.ThrowIfCancellationRequested();
            output.Write(strip);
            _position += strip.Length;
        }
        _page++;
    }

    private static byte[][] Compress(PixelImage image, int rows, CancellationToken cancellation)
    {
        var strips = new byte[(image.Height + rows - 1) / rows][];
        Parallel.For(0, strips.Length, new() { CancellationToken = cancellation, MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, i =>
        {
            var file = new MemoryStream();
            using (var packed = new ZLibStream(file, CompressionLevel.Optimal, leaveOpen: true))
            {
                var differences = new byte[image.BytesPerLine];
                for (var y = i * rows; y < Math.Min(image.Height, (i + 1) * rows); y++)
                {
                    ToDifferences(image.Line(y), differences, image.BytesPerPixel);
                    packed.Write(differences);
                }
            }
            // Directories and strips start on an even byte.
            if (file.Length % 2 != 0) file.WriteByte(0);
            strips[i] = file.ToArray();
        });
        return strips;
    }

    /// <summary>Each sample becomes its difference with the one on its left, which compresses far better.</summary>
    private static void ToDifferences(ReadOnlySpan<byte> line, Span<byte> differences, int samples)
    {
        line[..samples].CopyTo(differences);
        for (var x = samples; x < line.Length; x++) differences[x] = (byte)(line[x] - line[x - samples]);
    }

    private void WriteHeader()
    {
        output.Write([(byte)'I', (byte)'I', 42, 0, HeaderSize, 0, 0, 0]);
        _position = HeaderSize;
    }

    /// <summary>The directory of the page, then the values too long for it.</summary>
    private byte[] Describe(PixelImage image, double resolution, int rows, byte[][] strips)
    {
        const int directorySize = 2 + EntryCount * EntrySize + 4;
        var samples = image.BytesPerPixel;
        var lists = strips.Length > 1 ? strips.Length * 4 : 0;
        // Bits of each sample, the resolution, then the places and the sizes of the strips.
        var (bitsAt, resolutionAt, offsetsAt, sizesAt) = (directorySize, directorySize + 8, directorySize + 16, directorySize + 16 + lists);
        var bytes = new byte[directorySize + 16 + 2 * lists];
        var start = _position + bytes.Length;
        var end = start + strips.Sum(s => (long)s.Length);
        if (end > LargestFile) throw new TiffTooLargeException();

        var at = 0;
        Put16(EntryCount);
        Entry(254, Long, 1, _pageCount > 1 ? 2u : 0);
        Entry(256, Long, 1, (uint)image.Width);
        Entry(257, Long, 1, (uint)image.Height);
        Entry(258, Short, samples, samples == 1 ? 8 : Place(bitsAt));
        Entry(259, Short, 1, 8);
        Entry(262, Short, 1, samples == 1 ? 1u : 2);
        Entry(273, Long, strips.Length, strips.Length == 1 ? (uint)start : Place(offsetsAt));
        Entry(277, Short, 1, (uint)samples);
        Entry(278, Long, 1, (uint)rows);
        Entry(279, Long, strips.Length, strips.Length == 1 ? (uint)strips[0].Length : Place(sizesAt));
        Entry(282, Rational, 1, Place(resolutionAt));
        Entry(283, Rational, 1, Place(resolutionAt));
        Entry(296, Short, 1, 2);
        Entry(317, Short, 1, 2);
        Put32(_page + 1 < _pageCount ? (uint)end : 0);

        at = bitsAt;
        for (var i = 0; i < samples; i++) Put16(8);
        at = resolutionAt;
        Put32((uint)Math.Round(resolution * 10_000));
        Put32(10_000);
        if (strips.Length == 1) return bytes;
        at = offsetsAt;
        foreach (var strip in strips)
        {
            Put32((uint)start);
            start += strip.Length;
        }
        foreach (var strip in strips) Put32((uint)strip.Length);
        return bytes;

        uint Place(int offset) => (uint)(_position + offset);

        void Entry(ushort tag, ushort type, int count, uint value)
        {
            Put16(tag);
            Put16(type);
            Put32((uint)count);
            Put32(value);
        }

        void Put16(ushort value)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(at), value);
            at += 2;
        }

        void Put32(uint value)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(at), value);
            at += 4;
        }
    }
}
