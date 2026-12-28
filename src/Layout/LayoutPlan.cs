using System.Numerics;

namespace PrinterApp.Layout;

/// <summary>A page on a side of a sheet.</summary>
/// <param name="ToSheet">From the points of the page to those of the sheet, y downwards. Scale and quarter turns only.</param>
/// <param name="Visible">The part of the sheet that the page may cover.</param>
public sealed record PlacedPage(int PageIndex, Matrix3x2 ToSheet, Area Visible);

/// <param name="Pages">Empty for the blank back of a last sheet.</param>
public sealed record SheetSide(IReadOnlyList<PlacedPage> Pages);

/// <param name="Back">Null when printing on one side.</param>
public sealed record PrintedSheet(SheetSide Front, SheetSide? Back);

/// <summary>One copy of the document, sheet by sheet.</summary>
public sealed record LayoutPlan(SheetFormat Format, IReadOnlyList<PrintedSheet> Sheets)
{
    public const int MostCopies = 999;

    /// <summary>In the order of printing: front, back, front, back.</summary>
    public IEnumerable<SheetSide> Sides => Sheets.SelectMany(s => s.Back is null ? new[] { s.Front } : [s.Front, s.Back]);

    /// <summary>For a printer that does not make the copies itself.</summary>
    /// <param name="copies">No more than <see cref="MostCopies"/>.</param>
    /// <param name="collated">1 2 3 1 2 3, rather than 1 1 2 2 3 3.</param>
    public LayoutPlan Repeat(int copies, bool collated)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(copies);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(copies, MostCopies);
        return copies == 1 ? this : this with { Sheets = new RepeatedSheets(Sheets, copies, collated) };
    }
}
