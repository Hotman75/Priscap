namespace PrinterApp.WebPages.Html;

/// <summary>From where to where a column goes, in CSS pixels of the page.</summary>
internal readonly record struct Reach(double Start, double End)
{
    /// <summary>The part of a column that an indent may take.</summary>
    public const double LargestIndent = 0.3;

    public double Width => End - Start;

    /// <summary>What stays empty before a text, inside of the column it is written in.</summary>
    public double Indent { get; init; }

    /// <summary>The width that the indent leaves on a phone. Null for a text that only needs a part of the column.</summary>
    public double? Kept { get; init; }

    /// <summary>As a margin. Null for none.</summary>
    public string? IndentStyle => (Indent, Kept) switch
    {
        ( <= 0, _) => null,
        // Less on a phone, where it would leave no room.
        (_, { } kept) => $"min({Element.Pixels(Indent)},max(0px,100% - {Element.Pixels(kept)}))",
        _ => $"min({Element.Pixels(Indent)},{Element.Number(LargestIndent * 100)}%)",
    };
}
