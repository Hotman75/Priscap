using PrinterApp.Imaging;
using PrinterApp.WebPages.Pixels;
using PrinterApp.WebPages.Sheets;

namespace PrinterApp.WebPages.Shapes;

/// <summary>A sheet made smaller, in the two ways that shapes are looked for.</summary>
/// <param name="Fine">Two pixels for each CSS pixel.</param>
/// <param name="Colors">Without its letters nor its lines, one pixel for each CSS pixel.</param>
internal sealed record SheetViews(PixelImage Fine, PixelImage Colors)
{
    public static SheetViews Of(Sheet sheet, CancellationToken cancellation)
    {
        var fine = AreaResampler.Resize(sheet.Picture, sheet.Width * 2, sheet.Height * 2, cancellation);
        return new(fine, MedianFilter.Apply(AreaResampler.Resize(fine, sheet.Width, sheet.Height, cancellation), cancellation));
    }

    /// <param name="contrast">Between a line, or a letter, and what is behind it.</param>
    /// <returns>For each fine pixel.</returns>
    public Bits FindInk(double contrast, CancellationToken cancellation)
    {
        var ink = new Bits(Fine.Width, Fine.Height);
        for (var y = 0; y < ink.Height; y++)
        {
            cancellation.ThrowIfCancellationRequested();
            var line = Fine.Line(y);
            var behind = Colors.Line(Math.Min(Colors.Height - 1, y / 2));
            for (var x = 0; x < ink.Width; x++)
            {
                var (at, under) = (x * 3, Math.Min(Colors.Width - 1, x / 2) * 3);
                ink[x, y] = Math.Abs(line[at] - behind[under]) > contrast || Math.Abs(line[at + 1] - behind[under + 1]) > contrast || Math.Abs(line[at + 2] - behind[under + 2]) > contrast;
            }
        }
        return ink;
    }
}
