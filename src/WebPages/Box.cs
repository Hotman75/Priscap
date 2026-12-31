namespace PrinterApp.WebPages;

/// <summary>A place on a page, in CSS pixels unless said otherwise.</summary>
internal readonly record struct Box(double X, double Y, double Width, double Height)
{
    public double Right => X + Width;

    public double Bottom => Y + Height;

    public double MiddleX => X + Width / 2;

    public double MiddleY => Y + Height / 2;

    public double Area => Width * Height;

    public static Box Between(double left, double top, double right, double bottom) => new(left, top, right - left, bottom - top);

    /// <param name="boxes">At least one.</param>
    public static Box Around(IEnumerable<Box> boxes) => boxes.Aggregate((a, b) =>
        Between(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.Right, b.Right), Math.Max(a.Bottom, b.Bottom)));

    public bool Holds(Box other, double margin = 3) =>
        other.X >= X - margin && other.Y >= Y - margin && other.Right <= Right + margin && other.Bottom <= Bottom + margin;

    /// <param name="margin">How far they may be. Less than zero for how much they must overlap.</param>
    public bool Touches(Box other, double margin) =>
        other.X < Right + margin && other.Right > X - margin && other.Y < Bottom + margin && other.Bottom > Y - margin;

    /// <summary>From fine pixels to CSS pixels.</summary>
    public Box Halved() => new(X / 2, Y / 2, Width / 2, Height / 2);

    /// <summary>From CSS pixels to fine pixels.</summary>
    public Box Doubled() => new(X * 2, Y * 2, Width * 2, Height * 2);

    public bool HoldsMiddleOf(Box other) =>
        other.MiddleX >= X && other.MiddleX <= Right && other.MiddleY >= Y && other.MiddleY <= Bottom;

    /// <summary>The same place on a page seen in a mirror.</summary>
    /// <param name="width">Of the page.</param>
    public Box Mirror(double width) => this with { X = width - Right };
}
