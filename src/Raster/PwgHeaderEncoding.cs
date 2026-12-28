using System.Buffers.Binary;
using System.Text;

namespace PrinterApp.Raster;

/// <summary>Lays out a page header as in PWG 5102.4, table 1.</summary>
internal static class PwgHeaderEncoding
{
    public const int Length = 1796;

    private const int StringLength = 64, BitsPerColor = 8, White = 0xFFFFFF;

    /// <param name="header">Filled with zeros.</param>
    public static void Write(PwgPageHeader page, int totalPages, Span<byte> header)
    {
        Text(header, 0, "PwgRaster");
        Text(header, 64, page.MediaColor);
        Text(header, 128, page.MediaType);
        Text(header, 192, page.PrintContentOptimize);
        Number(header, 272, page.Sides == Sides.OneSided ? 0 : 1); // Duplex
        Number(header, 276, page.HorizontalResolution);
        Number(header, 280, page.VerticalResolution);
        if (page.HasLegacyImagingBox)
        {
            Number(header, 292, page.PageWidth);
            Number(header, 296, page.PageHeight);
        }
        Number(header, 308, page.IsLongEdgeFirst ? 1 : 0);
        Number(header, 324, page.MediaPosition);
        Number(header, 328, page.MediaWeight);
        Number(header, 352, page.PageWidth);
        Number(header, 356, page.PageHeight);
        Number(header, 368, page.Sides == Sides.TwoSidedShortEdge ? 1 : 0); // Tumble
        Number(header, 372, page.Width);
        Number(header, 376, page.Height);
        Number(header, 384, BitsPerColor);
        Number(header, 388, BitsPerColor * page.BytesPerPixel);
        Number(header, 392, page.BytesPerLine);
        Number(header, 400, (int)page.ColorSpace);
        Number(header, 420, page.BytesPerPixel); // number of colors
        Number(header, 452, totalPages);
        Number(header, 456, page.Transform.ReversesPixels ? -1 : 1);
        Number(header, 460, page.Transform.ReversesLines ? -1 : 1);
        if (page.ImageBox is { } box)
        {
            Number(header, 464, box.X);
            Number(header, 468, box.Y);
            Number(header, 472, box.X + box.Width);
            Number(header, 476, box.Y + box.Height);
        }
        Number(header, 480, White); // AlternatePrimary: what CUPS writes for every color space
        Number(header, 484, (int)page.Quality);
        Text(header, 1668, page.RenderingIntent);
        Text(header, 1732, page.PageSizeName);
    }

    private static void Number(Span<byte> header, int position, int value) =>
        BinaryPrimitives.WriteInt32BigEndian(header[position..], value);

    private static void Text(Span<byte> header, int position, string value)
    {
        if (value.Length >= StringLength || !Ascii.IsValid(value) || value.Contains('\0'))
            throw new ArgumentException($"\"{value}\" does not fit in a page header: 63 ASCII characters at most.");
        Encoding.ASCII.GetBytes(value, header.Slice(position, StringLength));
    }
}
