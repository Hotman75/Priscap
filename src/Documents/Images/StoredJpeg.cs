using System.Buffers.Binary;
using PrinterApp.Documents.Images.Metadata;

namespace PrinterApp.Documents.Images;

/// <summary>
/// The pixels of a JPEG as the file holds them, to be written elsewhere without compressing them again. What the
/// file tells besides is left out: a photo knows where, when and by which device it was taken.
/// </summary>
/// <param name="ResolutionAt">Where the resolution stands in the content. Null when the file has no room for it.</param>
internal sealed record StoredJpeg(byte[] Content, int? ResolutionAt)
{
    private const byte Comment = 0xFE;
    private const byte FirstApplication = 0xE0, LastApplication = 0xEF;

    /// <summary>Tells how the colors are stored: without it, they could be wrong.</summary>
    private const byte AdobeApplication = 0xEE;

    private const int JfifUnit = 7, JfifLength = 14;
    private const byte PixelsPerInch = 1;

    /// <summary>What says that the colors are the usual ones, with a resolution of 72 to be replaced.</summary>
    private static ReadOnlySpan<byte> Jfif => [0xFF, FirstApplication, 0, JfifLength + 2, (byte)'J', (byte)'F', (byte)'I', (byte)'F', 0, 1, 1, PixelsPerInch, 0, 72, 0, 72, 0, 0];

    /// <returns>Null for a file that others may not read, or not with the same colors.</returns>
    public static StoredJpeg? Read(ReadOnlySpan<byte> file)
    {
        var content = new MemoryStream(file.Length);
        content.Write([0xFF, 0xD8]);
        int? resolution = null;
        var isCommon = false;
        var hasUsualColors = false;
        var isAdobe = false;
        var walker = new JpegWalker(file);
        while (walker.MoveNext())
        {
            switch (walker.Marker)
            {
                case 0:
                    content.Write(walker.Part);
                    if (!isCommon) return null;
                    return resolution is null && hasUsualColors && !isAdobe ? WithJfif(content.ToArray()) : new(content.ToArray(), resolution);
                case FirstApplication when resolution is null && walker.Content.StartsWith("JFIF\0"u8) && walker.Content.Length >= JfifLength:
                    // Without the thumbnail, which may follow.
                    content.Write([0xFF, FirstApplication, 0, JfifLength + 2]);
                    resolution = (int)content.Position + JfifUnit;
                    content.Write(walker.Content[..(JfifLength - 2)]);
                    content.Write([0, 0]);
                    break;
                case AdobeApplication when walker.Content.StartsWith("Adobe"u8):
                    isAdobe = true;
                    content.Write(walker.Part);
                    break;
                case >= FirstApplication and <= LastApplication or Comment:
                    break;
                // The frame: baseline, extended or progressive, all with Huffman codes.
                case >= 0xC0 and <= 0xC2:
                    // Four colors are inks, which each reader turns into light in its own way.
                    isCommon = walker.Content is [8, _, _, _, _, 1 or 3, ..];
                    // Numbered otherwise, some readers would take them for red, green and blue.
                    hasUsualColors = walker.Content is [_, _, _, _, _, 1, ..] or [_, _, _, _, _, 3, 1, _, _, 2, _, _, 3, ..];
                    content.Write(walker.Part);
                    break;
                case 0xC3 or (>= 0xC5 and <= 0xC7) or (>= 0xC9 and <= 0xCB) or (>= 0xCD and <= 0xCF):
                    return null;
                default:
                    content.Write(walker.Part);
                    break;
            }
        }
        return null;
    }

    /// <summary>Phones and cameras often leave it out.</summary>
    private static StoredJpeg WithJfif(ReadOnlySpan<byte> content) => new([.. content[..2], .. Jfif, .. content[2..]], 2 + 4 + JfifUnit);

    /// <summary>As a file of its own, which gives its size on paper.</summary>
    /// <returns>Null when there is no room for the resolution, or when it is out of range.</returns>
    public byte[]? WithResolution(double x, double y)
    {
        if (ResolutionAt is not { } at) return null;
        if (Math.Round(Math.Min(x, y)) < 1 || Math.Round(Math.Max(x, y)) > ushort.MaxValue) return null;
        var file = (byte[])Content.Clone();
        file[at] = PixelsPerInch;
        BinaryPrimitives.WriteUInt16BigEndian(file.AsSpan(at + 1), (ushort)Math.Round(x));
        BinaryPrimitives.WriteUInt16BigEndian(file.AsSpan(at + 3), (ushort)Math.Round(y));
        return file;
    }
}
