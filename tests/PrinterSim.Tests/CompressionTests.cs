using System.IO.Compression;
using PrinterApp.Ipp;
using PrinterApp.PrinterSim.Printing;

namespace PrinterApp.PrinterSim.Tests;

public sealed class CompressionTests
{
    private const int Limit = 1_000_000;

    private static byte[] Compress(string method, int length)
    {
        using var output = new MemoryStream();
        using (Stream stream = method switch
        {
            "gzip" => new GZipStream(output, CompressionLevel.Fastest),
            "zlib" => new ZLibStream(output, CompressionLevel.Fastest),
            _ => new DeflateStream(output, CompressionLevel.Fastest),
        })
        {
            stream.Write(new byte[length]);
        }
        return output.ToArray();
    }

    [Theory]
    [InlineData("gzip", "gzip")]
    [InlineData("deflate", "deflate")]
    [InlineData("zlib", "deflate")]
    public void A_document_expands_up_to_the_limit_and_no_further(string written, string announced)
    {
        Assert.Equal(Limit, DocumentCompression.Expand(Compress(written, Limit), announced, Limit).Length);
        var bomb = Compress(written, 100 * Limit);
        var before = GC.GetAllocatedBytesForCurrentThread();
        var refusal = Assert.Throws<IppRefusal>(() => DocumentCompression.Expand(bomb, announced, Limit));
        Assert.Equal(IppStatus.CompressionError, refusal.Status);
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 20 * Limit); // it stops at the limit
    }
}
