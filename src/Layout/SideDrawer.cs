using PrinterApp.Documents;
using PrinterApp.Imaging;
using PrinterApp.Imaging.Ink;

namespace PrinterApp.Layout;

/// <summary>Draws one side, whole or in bands, with less ink on its filled areas when asked to.</summary>
public sealed class SideDrawer(IOpenDocument document, SheetFormat format, SheetSide side, InkSaving saving)
{
    private (PixelFormat Pixels, InkSaver Saver)? _prepared;

    public PixelImage Draw(double dotsPerInch, PixelFormat pixels, CancellationToken cancellation = default)
    {
        var image = SideRenderer.Draw(document, format, side, dotsPerInch, pixels, cancellation);
        Save(image, dotsPerInch, 0, cancellation);
        return image;
    }

    /// <inheritdoc cref="SideRenderer.DrawBand"/>
    public void DrawBand(double dotsPerInch, PixelImage target, int firstLine, CancellationToken cancellation = default)
    {
        SideRenderer.DrawBand(document, side, dotsPerInch, target, firstLine, cancellation);
        Save(target, dotsPerInch, firstLine, cancellation);
    }

    private void Save(PixelImage image, double dotsPerInch, int firstLine, CancellationToken cancellation)
    {
        if (saving == InkSaving.None) return;
        if (_prepared is not { } ready || ready.Pixels != image.Format)
        {
            var whole = SideRenderer.Draw(document, format, side, SolidMap.DotsPerInch, image.Format, cancellation);
            _prepared = ready = (image.Format, new(SolidMap.From(whole, cancellation), saving));
        }
        ready.Saver.Apply(image, dotsPerInch, firstLine);
    }
}
