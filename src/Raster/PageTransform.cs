namespace PrinterApp.Raster;

/// <summary>
/// What must be done to the pixels of a page before they are written. The writers never do it: they send the lines
/// as they come. Both together are a rotation by 180 degrees.
/// </summary>
/// <param name="ReversesPixels">Each line goes from right to left: CrossFeedTransform is -1.</param>
/// <param name="ReversesLines">The lines go from bottom to top: FeedTransform is -1.</param>
public readonly record struct PageTransform(bool ReversesPixels, bool ReversesLines)
{
    /// <summary>
    /// The rule of PWG 5102.4: section 4.3.2.8, table 9, in agreement with section 5.1.1. A front is never transformed.
    /// </summary>
    public static PageTransform For(Sides sides, SheetBack sheetBack, bool isBack) => (isBack, sides, sheetBack) switch
    {
        (true, Sides.TwoSidedLongEdge, SheetBack.Flipped) => new(false, true),
        (true, Sides.TwoSidedLongEdge, SheetBack.Rotated) => new(true, true),
        (true, Sides.TwoSidedShortEdge, SheetBack.Flipped) => new(true, false),
        (true, Sides.TwoSidedShortEdge, SheetBack.ManualTumble) => new(true, true),
        _ => default,
    };
}
