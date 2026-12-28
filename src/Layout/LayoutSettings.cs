namespace PrinterApp.Layout;

public enum PageOrientation
{
    /// <summary>The way that suits the pages best.</summary>
    Automatic,
    Portrait,
    Landscape,
}

public enum PageScaling
{
    /// <summary>As large as the sheet allows, whole.</summary>
    Fit,

    /// <summary>Reduced when too large, never enlarged.</summary>
    ShrinkToFit,

    /// <summary>As it is, even if the edges are lost.</summary>
    ActualSize,

    /// <summary>No white left, even if the edges are lost.</summary>
    Fill,

    /// <summary>By <see cref="LayoutSettings.ScalePercent"/>.</summary>
    Custom,
}

public sealed record LayoutSettings
{
    public const int SmallestScale = 10;
    public const int LargestScale = 400;

    public static IReadOnlyList<int> PagesPerSheetChoices { get; } = [1, 2, 4, 6, 9, 16];

    public required SheetFormat Sheet { get; init; }

    public PageOrientation Orientation { get; init; }

    public PageScaling Scaling { get; init; }

    public int ScalePercent { get; init; } = 100;

    /// <summary>One of <see cref="PagesPerSheetChoices"/>, on each side of the sheet.</summary>
    public int PagesPerSheet { get; init; } = 1;

    /// <summary>Wanted margins. The printer's own still apply where they are larger.</summary>
    public Margins Margins { get; init; }

    public bool TwoSided { get; init; }
}
