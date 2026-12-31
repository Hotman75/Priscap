namespace PrinterApp.WebPages.Html;

/// <summary>From where to where a column goes, in CSS pixels of the page.</summary>
internal readonly record struct Reach(double Start, double End)
{
    /// <summary>The part of a column that an indent may take.</summary>
    public const double LargestIndent = 0.3;

    public double Width => End - Start;

    /// <summary>What stays empty before a text, inside of the column it is written in.</summary>
    public double Indent { get; init; }
}
