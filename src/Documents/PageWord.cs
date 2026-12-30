namespace PrinterApp.Documents;

/// <summary>In fractions of the page as it is seen, from its top left corner.</summary>
public readonly record struct PagePoint(double X, double Y);

/// <summary>A word read on the picture of a page, and where it stands. Its line may lean.</summary>
/// <param name="Start">Where the word starts, at its foot.</param>
/// <param name="End">Where it ends, at its foot.</param>
/// <param name="Top">Above its start.</param>
/// <param name="IsFollowedBySpace">False in the middle of a sentence written without spaces, as in Chinese or in Japanese.</param>
public sealed record PageWord(string Text, PagePoint Start, PagePoint End, PagePoint Top, bool IsFollowedBySpace = true)
{
    /// <summary>How thick its strokes are, as a fraction of the width of the page. Null when they were not measured.</summary>
    public double? Stroke { get; init; }

    /// <summary>Where the dot of a list that stands before the word starts, on the side where the reading starts, as a fraction of the width of the page. Null when there is none.</summary>
    public double? Dot { get; init; }
}
