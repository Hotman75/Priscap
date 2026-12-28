using PrinterApp.Ipp.Wire;

namespace PrinterApp.PrinterSim.Documents;

/// <summary>What a printer received, after decompression.</summary>
/// <param name="Format">The format recognised in the bytes, or null.</param>
/// <param name="Attributes">The job attributes the printer kept.</param>
/// <param name="PageCount">1 for the formats that are not decoded.</param>
public sealed record ReceivedDocument(int JobId, string? Format, ReadOnlyMemory<byte> Data, IppAttributes Attributes, int PageCount)
{
    /// <summary>Decodes the pages again at each call; empty for a format that is not raster.</summary>
    public IReadOnlyList<RasterPage> ReadPages() => DecodePages(Format, Data) ?? [];

    /// <exception cref="InvalidDocumentException">The printer would not print it.</exception>
    public static ReceivedDocument Open(int jobId, string announced, ReadOnlyMemory<byte> data, IppAttributes attributes)
    {
        if (data.IsEmpty) throw new InvalidDocumentException("The document is empty.");
        var format = DocumentFormats.Recognize(data.Span);
        if (DocumentFormats.IsKnown(announced) && format != announced)
            throw new InvalidDocumentException($"Announced as {announced}, recognised as {format ?? "nothing known"}.");
        if (format == DocumentFormats.Jpeg) JpegStructure.Check(data.Span);
        var pages = DecodePages(format, data)?.Count ?? 1;
        return new(jobId, format, data, attributes, pages);
    }

    /// <returns>Null for a format that is not raster.</returns>
    private static IReadOnlyList<RasterPage>? DecodePages(string? format, ReadOnlyMemory<byte> data) => format switch
    {
        DocumentFormats.PwgRaster => PwgRasterDecoder.Decode(data),
        DocumentFormats.AppleRaster => UrfDecoder.Decode(data),
        _ => null,
    };
}
