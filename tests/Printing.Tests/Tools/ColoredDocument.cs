using System.Numerics;
using PrinterApp.Documents;
using PrinterApp.Imaging;

namespace PrinterApp.Printing.Tests;

/// <summary>Pages of colored cells: no two pages are alike, and none looks the same once turned.</summary>
internal sealed class ColoredDocument(int pages) : IOpenDocument
{
    /// <summary>The page that cannot be drawn.</summary>
    public int? Damaged { get; init; }

    /// <summary>Called before each drawing.</summary>
    public Action<int>? Drawing { get; init; }

    public int PageCount { get; } = pages;

    public PageSize GetPageSize(int pageIndex) => new(595, 842);

    public void DrawPage(int pageIndex, PixelImage target, Matrix3x2 toTarget, PixelRectangle clip, CancellationToken cancellation = default)
    {
        cancellation.ThrowIfCancellationRequested();
        Drawing?.Invoke(pageIndex);
        if (pageIndex == Damaged) throw new DocumentException(DocumentError.Damaged);
        Assert.True(Matrix3x2.Invert(toTarget, out var toPage));
        for (var y = clip.Y; y < clip.Y + clip.Height; y++)
        {
            var line = target.Line(y);
            for (var x = clip.X; x < clip.X + clip.Width; x++)
            {
                var place = Vector2.Transform(new(x + 0.5f, y + 0.5f), toPage);
                var cell = (int)(place.X / 37.3f) + ((int)(place.Y / 41.7f) * 16) + (pageIndex * 7);
                if (target.Format == PixelFormat.Gray8) line[x] = (byte)(cell % 251);
                else (line[x * 3], line[(x * 3) + 1], line[(x * 3) + 2]) = ((byte)(cell % 251), (byte)(cell % 13 * 19), (byte)(cell % 5 * 50));
            }
        }
    }

    public void Dispose()
    {
    }
}
