using PrinterApp.WebPages.Pixels;
using PrinterApp.WebPages.Shapes;

namespace PrinterApp.WebPages.Plan;

/// <summary>What a button or an area is drawn with.</summary>
/// <param name="Color">Null when the paper is seen.</param>
/// <param name="Line">Around it. Null when there is none.</param>
/// <param name="IsDashed">For that line.</param>
internal sealed record Surface(Shade? Color, Gradient? Gradient, Shade? Line, double Thickness, double Radius, bool IsDashed = false)
{
    /// <returns>Null for a shape that holds nothing.</returns>
    public static Surface? Of(Shape shape) => shape switch
    {
        Fill fill => new(fill.Color, fill.Gradient, null, 0, fill.Radius),
        Frame frame => new(null, null, frame.Line, frame.Thickness, frame.Radius, frame.IsDashed),
        _ => null,
    };
}
