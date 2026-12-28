using PrinterApp.Documents.Drawing;
using PrinterApp.Imaging;

namespace PrinterApp.Documents.Images.Resampling;

internal static class ImageRenderer
{
    /// <summary>Over the whole target, a slant of less than this many pixels is only a rounding error.</summary>
    private const double InvisibleSlant = 0.05;

    /// <param name="toStored">From the pixels of the target to those of the image as it is stored.</param>
    public static void Draw(RgbaImage image, PixelImage target, Affine toStored, PageArea area, CancellationToken cancellation)
    {
        if (IsStraight(toStored, Math.Max(target.Width, target.Height)))
            StraightResampler.Draw(image, PixelOutput.To(target), toStored, area.Columns, area.Lines, cancellation);
        else
            SlantedResampler.Draw(image, PixelOutput.To(target), toStored, area, cancellation);
    }

    private static bool IsStraight(Affine m, int length)
    {
        var limit = InvisibleSlant / length;
        return (Math.Abs(m.B) <= limit * Math.Abs(m.D) && Math.Abs(m.C) <= limit * Math.Abs(m.A))
            || (Math.Abs(m.A) <= limit * Math.Abs(m.C) && Math.Abs(m.D) <= limit * Math.Abs(m.B));
    }
}
