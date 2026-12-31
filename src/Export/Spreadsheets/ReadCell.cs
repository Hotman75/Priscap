namespace PrinterApp.Export.Spreadsheets;

/// <summary>A cell as it is written: with its number when it holds one.</summary>
/// <param name="IsAlone">Whether its row holds nothing else: its text may go over the empty cells after it.</param>
internal sealed record ReadCell(SpreadsheetCell Cell, CellNumber? Number, bool IsAlone, bool IsRightToLeft)
{
    /// <summary>What a cell shows where something in it could not be read.</summary>
    private const string Unknown = "?";

    /// <summary>Behind what has to be read again on the paper.</summary>
    public const string DoubtColor = "FFF0A0";

    public string Text { get; } = (Texts.OfficeFile.Clean(Cell.Text), Cell.IsDoubtful) switch
    {
        (var text, false) => text,
        var (text, _) => string.IsNullOrWhiteSpace(text) ? Unknown : $"{text} {Unknown}",
    };

    public CellSide Side => Cell.Side != CellSide.Unset ? Cell.Side : Number is null ? CellSide.Start : CellSide.End;

    /// <summary>Whether its text needs more than one line.</summary>
    public bool IsLong => !IsAlone && Text.Length > ReadPage.Widest - ReadPage.Room;

    public static IReadOnlyList<ReadPage> Of(IReadOnlyList<SpreadsheetPage> pages)
    {
        var reader = NumberReader.For(pages.SelectMany(p => p.Rows).SelectMany(r => r).OfType<SpreadsheetCell>().Where(c => c is { IsDoubtful: false, IsOnlyText: false }).Select(c => c.Text));
        return [.. pages.Select(p => new ReadPage([.. p.Rows.Select(r => r.Select(c => Read(c, p, r)).ToArray())], p.IsRightToLeft))];

        ReadCell? Read(SpreadsheetCell? cell, SpreadsheetPage page, IReadOnlyList<SpreadsheetCell?> row) => cell is null ? null
            : new(cell, cell.IsDoubtful || cell.IsOnlyText ? null : reader.Read(cell.Text), row.Count(c => c is not null) == 1, page.IsRightToLeft);
    }
}

internal sealed record ReadPage(IReadOnlyList<ReadCell?[]> Rows, bool IsRightToLeft)
{
    /// <summary>In letters.</summary>
    public const int Narrowest = 9, Widest = 70, Room = 2;

    /// <summary>In letters, for each column. A text alone goes over the empty cells after it. A number does not: it would show as "####".</summary>
    public int[] Widths => [.. Enumerable.Range(0, Rows.Select(r => r.Length).DefaultIfEmpty().Max()).Select(i =>
        Math.Clamp(Rows.Where(r => i < r.Length && r[i] is { IsAlone: false } or { Number: not null }).Select(r => r[i]!.Text.Length + Room).DefaultIfEmpty().Max(), Narrowest, Widest))];
}
