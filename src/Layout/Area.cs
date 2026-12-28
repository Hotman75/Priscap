namespace PrinterApp.Layout;

/// <summary>A rectangle of a sheet, in points from its top left corner.</summary>
public readonly record struct Area(double Left, double Top, double Width, double Height)
{
    public double Right => Left + Width;

    public double Bottom => Top + Height;

    public bool IsEmpty => !(Width > 0 && Height > 0);

    public static Area FromEdges(double left, double top, double right, double bottom) =>
        new(left, top, Math.Max(0, right - left), Math.Max(0, bottom - top));

    public Area Intersect(Area other) =>
        FromEdges(Math.Max(Left, other.Left), Math.Max(Top, other.Top), Math.Min(Right, other.Right), Math.Min(Bottom, other.Bottom));
}
