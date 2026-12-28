using System.Numerics;
using PrinterApp.Documents;

namespace PrinterApp.Layout;

/// <summary>Puts one page in one area.</summary>
internal static class PagePlacer
{
    /// <param name="area">Where the page is centered, on the sheet as fed.</param>
    /// <param name="visible">What it may cover.</param>
    /// <param name="turned">A quarter turn counterclockwise: the top of the page goes to the left of the sheet, as IPP defines landscape.</param>
    public static PlacedPage Place(int index, PageSize page, Area area, Area visible, bool turned, PageScaling scaling, int percent)
    {
        var (width, height) = turned ? (page.Height, page.Width) : (page.Width, page.Height);
        var scale = Scale(scaling, percent, area.Width / width, area.Height / height);
        var left = area.Left + (area.Width - width * scale) / 2;
        var top = area.Top + (area.Height - height * scale) / 2;
        var s = (float)scale;
        var matrix = turned
            ? new Matrix3x2(0, -s, s, 0, (float)left, (float)(top + height * scale))
            : new Matrix3x2(s, 0, 0, s, (float)left, (float)top);
        return new(index, matrix, visible);
    }

    private static double Scale(PageScaling scaling, int percent, double horizontal, double vertical) => scaling switch
    {
        PageScaling.Fit => Math.Min(horizontal, vertical),
        PageScaling.ShrinkToFit => Math.Min(1, Math.Min(horizontal, vertical)),
        PageScaling.Fill => Math.Max(horizontal, vertical),
        PageScaling.Custom => percent / 100.0,
        _ => 1,
    };
}
