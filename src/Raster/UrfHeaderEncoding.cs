using System.Buffers.Binary;

namespace PrinterApp.Raster;

/// <summary>
/// Lays out the headers of Apple Raster, which has no public specification. The positions are those CUPS writes and
/// reads (cups/raster-stream.c); bytes 6 to 11 and 24 to 31 have no known meaning and stay at 0.
/// </summary>
internal static class UrfHeaderEncoding
{
    public const int FileLength = 12, PageLength = 32;

    /// <summary>The number of a media type is its position. The same as MT in urf-supported.</summary>
    private static readonly string[] MediaTypes =
    [
        "auto", "stationery", "transparency", "envelope", "cardstock", "labels", "stationery-letterhead", "disc",
        "photographic-matte", "photographic-satin", "photographic-semi-gloss", "photographic-glossy", "photographic-high-gloss", "other",
    ];

    public static void WriteFile(int totalPages, Span<byte> header)
    {
        "UNIRAST\0"u8.CopyTo(header);
        BinaryPrimitives.WriteInt32BigEndian(header[8..], totalPages);
    }

    /// <param name="header">Filled with zeros.</param>
    public static void WritePage(UrfPageHeader page, Span<byte> header)
    {
        header[0] = (byte)(8 * page.BytesPerPixel);
        header[1] = (byte)(page.ColorSpace == RasterColorSpace.Srgb ? 1 : 0);
        header[2] = page.Sides switch { Sides.TwoSidedShortEdge => 2, Sides.TwoSidedLongEdge => 3, _ => 1 };
        header[3] = (byte)page.Quality;
        header[4] = (byte)Math.Max(0, Array.IndexOf(MediaTypes, page.MediaType)); // a type without a number: the printer chooses
        header[5] = (byte)page.MediaPosition;
        BinaryPrimitives.WriteInt32BigEndian(header[12..], page.Width);
        BinaryPrimitives.WriteInt32BigEndian(header[16..], page.Height);
        BinaryPrimitives.WriteInt32BigEndian(header[20..], page.Resolution);
    }
}
