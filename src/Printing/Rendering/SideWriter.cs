using PrinterApp.Documents;
using PrinterApp.Imaging;
using PrinterApp.Layout;
using PrinterApp.Printing.Recipes;
using PrinterApp.Raster;

namespace PrinterApp.Printing.Rendering;

/// <summary>Draws sides band after band into a raster file, turned the way the printer wants its backs.</summary>
internal sealed class SideWriter(IOpenDocument document, SheetFormat format, PrintRecipe recipe)
{
    private const int LargestBand = 32 * 1024 * 1024;

    private readonly (int Width, int Height) _size = format.PixelsAt(recipe.Resolution);
    private PixelImage? _band;
    private (SheetSide Side, SideDrawer Drawer)? _last;
    private byte[] _expanded = [];

    public void Write(RasterWriter output, SheetSide? side, PageTransform transform, CancellationToken cancellation)
    {
        var band = _band ??= CreateBand();
        for (var done = 0; done < _size.Height;)
        {
            cancellation.ThrowIfCancellationRequested();
            var count = Math.Min(band.Height, _size.Height - done);
            var part = count == band.Height ? band : new PixelImage(band.Width, count, band.Format, band.Pixels[..(count * band.BytesPerLine)]);
            Draw(side, part, transform.ReversesLines ? _size.Height - done - count : done, cancellation);
            Turn(part, transform);
            output.WriteLines(ToSend(part), cancellation);
            done += count;
        }
    }

    private PixelImage CreateBand()
    {
        var pixels = recipe.Color.IsGray ? PixelFormat.Gray8 : PixelFormat.Rgb24;
        return PixelImage.Create(_size.Width, Math.Clamp(LargestBand / (_size.Width * (int)pixels), 1, _size.Height), pixels);
    }

    private void Draw(SheetSide? side, PixelImage band, int firstLine, CancellationToken cancellation)
    {
        if (side is null)
        {
            band.Pixels.Span.Fill(255);
            return;
        }
        // The bands of a side, and its copies in a row, share what was learned about it.
        if (_last is not { } last || !ReferenceEquals(last.Side, side)) _last = last = (side, new(document, format, side, recipe.InkSaving));
        last.Drawer.DrawBand(recipe.Resolution, band, firstLine, cancellation);
    }

    private static void Turn(PixelImage band, PageTransform transform)
    {
        if (transform.ReversesLines)
        {
            var kept = new byte[band.BytesPerLine];
            for (int top = 0, bottom = band.Height - 1; top < bottom; top++, bottom--)
            {
                band.Line(top).CopyTo(kept);
                band.Line(bottom).CopyTo(band.Line(top));
                kept.CopyTo(band.Line(bottom));
            }
        }
        if (!transform.ReversesPixels) return;
        for (var y = 0; y < band.Height; y++)
        {
            var line = band.Line(y);
            line.Reverse();
            if (band.Format != PixelFormat.Rgb24) continue;
            // The three colors of each pixel were reversed too.
            for (var x = 0; x < line.Length; x += 3) (line[x], line[x + 2]) = (line[x + 2], line[x]);
        }
    }

    private ReadOnlySpan<byte> ToSend(PixelImage band)
    {
        var pixels = band.Pixels.Span[..(band.Height * band.BytesPerLine)];
        if (!recipe.Color.IsGray || !recipe.SendsColorPixels) return pixels;
        if (_expanded.Length < pixels.Length * 3) _expanded = new byte[pixels.Length * 3];
        for (var i = 0; i < pixels.Length; i++) _expanded.AsSpan(i * 3, 3).Fill(pixels[i]);
        return _expanded.AsSpan(0, pixels.Length * 3);
    }
}
