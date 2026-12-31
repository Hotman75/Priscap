namespace PrinterApp.Export.Spreadsheets;

/// <summary>What goes on a sheet of a spreadsheet: a page of paper.</summary>
/// <param name="Rows">Of any length. Null for an empty cell.</param>
public sealed record SpreadsheetPage(IReadOnlyList<IReadOnlyList<SpreadsheetCell?>> Rows, bool IsRightToLeft = false);

/// <param name="Text">As it is on the paper.</param>
/// <param name="IsInTable">Whether it has lines around it.</param>
/// <param name="IsDoubtful">Whether a part of it could not be read. It stays a text, and its color says so.</param>
public sealed record SpreadsheetCell(string Text, CellSide Side = CellSide.Unset, bool IsBold = false, bool IsInTable = false, bool IsDoubtful = false)
{
    /// <summary>Whether it is not a number, even if it looks like one: two amounts side by side are not a larger one.</summary>
    public bool IsOnlyText { get; init; }
}

/// <summary>Where a text leans. When it is not set, a number goes to the end and a text to the start.</summary>
public enum CellSide { Unset, Start, Center, End }
