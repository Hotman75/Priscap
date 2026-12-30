using PrinterApp.Documents;

namespace PrinterApp.WindowsOcr;

/// <summary>Leaning text is read on a picture turned around its center: this brings a point back to the page.</summary>
/// <param name="degrees">Clockwise, as the text leans.</param>
/// <param name="width">Of the picture, in pixels.</param>
/// <param name="height">Of the picture, in pixels.</param>
internal sealed class PictureTurn(double degrees, int width, int height)
{
    private readonly double _sin = Math.Sin(degrees * Math.PI / 180), _cos = Math.Cos(degrees * Math.PI / 180);

    /// <param name="x">In pixels, on the turned picture.</param>
    /// <param name="y">In pixels, on the turned picture.</param>
    public PagePoint Back(double x, double y)
    {
        var (fromCenterX, fromCenterY) = (x - width / 2.0, y - height / 2.0);
        return new(
            (fromCenterX * _cos - fromCenterY * _sin + width / 2.0) / width,
            (fromCenterX * _sin + fromCenterY * _cos + height / 2.0) / height);
    }
}
