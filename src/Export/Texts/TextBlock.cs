namespace PrinterApp.Export.Texts;

/// <summary>A piece of a text by what it is for, and not by where it stands.</summary>
internal abstract record TextBlock(bool IsRightToLeft);

/// <param name="Level">From 1, the highest.</param>
internal sealed record TextHeading(int Level, string Text, bool IsRightToLeft) : TextBlock(IsRightToLeft);

internal sealed record TextPassage(string Text, bool IsBold, bool IsRightToLeft) : TextBlock(IsRightToLeft);

/// <param name="Items">The number of an item is null in a list that has none.</param>
internal sealed record TextList(bool IsNumbered, IReadOnlyList<TextMarker> Items, bool IsRightToLeft) : TextBlock(IsRightToLeft);

/// <param name="Text">Empty where the row has no cell.</param>
internal sealed record TextCell(string Text, bool IsBold = false);

/// <param name="Rows">All with the same number of cells. A cell can be empty.</param>
internal sealed record TextTable(IReadOnlyList<IReadOnlyList<TextCell>> Rows, bool IsRightToLeft) : TextBlock(IsRightToLeft);
