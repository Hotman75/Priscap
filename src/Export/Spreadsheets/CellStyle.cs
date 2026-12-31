namespace PrinterApp.Export.Spreadsheets;

/// <summary>What cells that look the same share.</summary>
internal readonly record struct CellStyle(NumberLook? Number, CellSide Side, bool IsBold, bool IsInTable, bool IsDoubtful, bool IsLong, bool IsRightToLeft)
{
    public static CellStyle Of(ReadCell cell) => new(cell.Number?.Look, cell.Side, cell.Cell.IsBold, cell.Cell.IsInTable, cell.Cell.IsDoubtful, cell.IsLong, cell.IsRightToLeft);

    /// <summary>All those of a file, each of them once.</summary>
    public static CellStyle[] In(IReadOnlyList<ReadPage> pages) => [.. pages.SelectMany(p => p.Rows).SelectMany(r => r).OfType<ReadCell>().Select(Of).Distinct()];
}
