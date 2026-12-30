namespace PrinterApp.Export.Texts;

/// <summary>A part of a line, away from the previous one: the cell of a table, or a price at the end of its row.</summary>
/// <param name="At">Where it starts, in points from the side where the reading starts.</param>
internal sealed record TextPart(string Text, double At)
{
    /// <summary>How thick its strokes are, in points. Null when they were not measured.</summary>
    public double? Stroke { get; init; }

    public bool IsBold { get; init; }
}

/// <summary>A line of text on a page. In points, from the side where the reading starts, and from the top.</summary>
/// <param name="Foot">Of its letters, those that go lower left aside: the same for all the lines of a text.</param>
/// <param name="Size">Of its letters.</param>
/// <param name="FirstWord">How wide its first word is.</param>
internal sealed record TextLine(IReadOnlyList<TextPart> Parts, double Lead, double Trail, double Foot, double Size, double FirstWord, bool IsRightToLeft)
{
    public string Text => string.Join(' ', Parts.Select(p => p.Text));

    public bool IsBold => Parts.All(p => p.IsBold);
}
