namespace PrinterApp.WebPages.Letters;

/// <summary>A word that is really there, and the zone it stands in.</summary>
/// <param name="Text">With the signs that stand next to it.</param>
/// <param name="Height">Of its line, as it was read.</param>
/// <param name="Dot">Where the dot of a list that stands before it starts. Null when there is none.</param>
internal sealed record SeenWord(string Text, WordInk Ink, object? Zone, double Height, bool IsFollowedBySpace, double? Dot)
{
    /// <summary>With the signs that stand next to it.</summary>
    public Box Box { get; init; } = Ink.Box;

    /// <summary>The part of the text that <see cref="Ink"/> shows.</summary>
    public string Drawn { get; init; } = Text;

    /// <summary>The place that was read alone, after the page, when the word comes from there.</summary>
    public Box? ReadAgainIn { get; init; }

    /// <summary>What the dot looks like, when it was read.</summary>
    public string Sign { get; init; } = "•";
}
