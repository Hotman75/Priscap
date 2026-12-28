using System.Numerics;
using PrinterApp.Documents;
using PrinterApp.Imaging;

namespace PrinterApp.Printing.Tests;

/// <summary>Pages that do not compress, so that a document is too large to hide in the buffers of the network.</summary>
internal sealed class NoiseDocument(int pages) : IOpenDocument
{
    public int PageCount { get; } = pages;

    public PageSize GetPageSize(int pageIndex) => new(595, 842);

    public void DrawPage(int pageIndex, PixelImage target, Matrix3x2 toTarget, PixelRectangle clip, CancellationToken cancellation = default)
    {
        var state = (uint)(pageIndex + 1);
        for (var y = clip.Y; y < clip.Y + clip.Height; y++)
        {
            foreach (ref var value in target.Line(y).Slice(clip.X, clip.Width))
            {
                state ^= state << 13;
                state ^= state >> 17;
                state ^= state << 5;
                value = (byte)state;
            }
        }
    }

    public void Dispose()
    {
    }
}
