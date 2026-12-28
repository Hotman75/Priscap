using System.IO.Compression;
using PrinterApp.Ipp;

namespace PrinterApp.PrinterSim.Printing;

internal static class DocumentCompression
{
    /// <summary>A few kilobytes can expand to gigabytes. This is several uncompressed pages in colour at 600 dpi.</summary>
    private const int LargestDocument = 512 * 1024 * 1024;

    /// <exception cref="IppRefusal">The document is damaged, or longer than the limit once expanded.</exception>
    public static ReadOnlyMemory<byte> Expand(ReadOnlyMemory<byte> document, string method, int limit = LargestDocument)
    {
        if (document.IsEmpty) return document;
        try
        {
            return method switch
            {
                "gzip" => Read(new GZipStream(Open(document), CompressionMode.Decompress), limit),
                "deflate" => ExpandDeflate(document, limit),
                _ => document,
            };
        }
        catch (InvalidDataException)
        {
            throw new IppRefusal(IppStatus.CompressionError, "The compressed document cannot be read.");
        }
    }

    /// <summary>IPP means bare RFC 1951 data; some clients add the zlib envelope.</summary>
    private static ReadOnlyMemory<byte> ExpandDeflate(ReadOnlyMemory<byte> document, int limit)
    {
        try
        {
            return Read(new DeflateStream(Open(document), CompressionMode.Decompress), limit);
        }
        catch (InvalidDataException)
        {
            return Read(new ZLibStream(Open(document), CompressionMode.Decompress), limit);
        }
    }

    private static MemoryStream Open(ReadOnlyMemory<byte> document) => new(document.ToArray(), writable: false);

    private static ReadOnlyMemory<byte> Read(Stream compressed, int limit)
    {
        using (compressed)
        {
            using var expanded = new MemoryStream();
            var buffer = new byte[64 * 1024];
            while (compressed.Read(buffer) is > 0 and var count)
            {
                if (count > limit - expanded.Length) throw new IppRefusal(IppStatus.CompressionError, "The document is too long once expanded.");
                expanded.Write(buffer, 0, count);
            }
            return expanded.Length > 0 ? expanded.ToArray() : throw new InvalidDataException();
        }
    }
}
