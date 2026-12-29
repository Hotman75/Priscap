using PrinterApp.Documents;
using PrinterApp.Imaging;
using PrinterApp.Imaging.Ink;

namespace PrinterApp.Layout;

/// <summary>Estimates what saving ink changes on a side of a sheet.</summary>
public static class InkGain
{
    /// <returns>The ink of the side as it is, then with the saving, in the unit of <see cref="InkMeter"/>.</returns>
    public static (double Before, double After) Of(
        IOpenDocument document, SheetFormat format, SheetSide side, InkSaving saving, PixelFormat pixels, CancellationToken cancellation = default)
    {
        // Fine enough for the edges of small text, which would otherwise look like pale grays.
        var image = SideRenderer.Draw(document, format, side, SolidMap.DotsPerInch, pixels, cancellation);
        var before = InkMeter.Measure(image);
        if (saving == InkSaving.None) return (before, before);
        new InkSaver(SolidMap.From(image, cancellation), saving).Apply(image, SolidMap.DotsPerInch, 0);
        cancellation.ThrowIfCancellationRequested();
        return (before, InkMeter.Measure(image));
    }
}
