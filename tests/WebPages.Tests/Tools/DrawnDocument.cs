using System.Numerics;
using PrinterApp.Documents;
using PrinterApp.Imaging;
using SkiaSharp;

namespace PrinterApp.WebPages.Tests.Tools;

/// <summary>Pages that look scanned: their paper is not quite white, and a little dirty.</summary>
internal sealed class DrawnDocument(params DrawnPage[] pages) : IOpenDocument
{
    private const float PointsPerPixel = 0.75f;

    /// <summary>What each level becomes under each kind of speck. Made once: a page has millions of pixels.</summary>
    private static readonly byte[][] Dirty = [.. Enumerable.Range(-4, 9).Select(n => Enumerable.Range(0, 256).Select(v => (byte)Math.Clamp(v + n, 0, 255)).ToArray())];

    private static readonly byte[] Specks = MakeSpecks();

    public int PageCount => pages.Length;

    /// <summary>Called each time a page is drawn.</summary>
    public Action? Drawing { get; init; }

    public PageSize GetPageSize(int pageIndex) => new(pages[pageIndex].Width * PointsPerPixel, pages[pageIndex].Height * PointsPerPixel);

    public void DrawPage(int pageIndex, PixelImage target, Matrix3x2 toTarget, PixelRectangle clip, CancellationToken cancellation = default)
    {
        Drawing?.Invoke();
        using var bitmap = new SKBitmap(target.Width, target.Height, SKColorType.Rgba8888, SKAlphaType.Opaque);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(pages[pageIndex].Paper);
            canvas.SetMatrix(new(toTarget.M11, toTarget.M21, toTarget.M31, toTarget.M12, toTarget.M22, toTarget.M32, 0, 0, 1));
            canvas.Scale(PointsPerPixel);
            pages[pageIndex].Draw(canvas);
        }
        var pixels = bitmap.GetPixelSpan();
        for (var y = 0; y < target.Height; y++)
        {
            var from = pixels.Slice(y * bitmap.RowBytes, target.Width * 4);
            var to = target.Line(y);
            var speck = y * 7919;
            for (var x = 0; x < target.Width; x++)
            {
                var dirty = Dirty[Specks[speck++ & (Specks.Length - 1)]];
                to[x * 3] = dirty[from[x * 4]];
                to[x * 3 + 1] = dirty[from[x * 4 + 1]];
                to[x * 3 + 2] = dirty[from[x * 4 + 2]];
            }
        }
    }

    public void Dispose()
    {
    }

    private static byte[] MakeSpecks()
    {
        var dirt = new Random(5);
        return [.. Enumerable.Range(0, 1 << 16).Select(_ => (byte)dirt.Next(Dirty.Length))];
    }
}
