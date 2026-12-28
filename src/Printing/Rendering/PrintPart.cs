using PrinterApp.Layout;

namespace PrinterApp.Printing.Rendering;

/// <summary>What goes into one job.</summary>
/// <param name="Sides">In the order of printing. Null for a back left white between two sheets.</param>
/// <param name="Copies">Those the printer makes itself.</param>
internal sealed record PrintPart(IReadOnlyList<SheetSide?> Sides, int Copies)
{
    /// <summary>Those that will come out, whoever makes the copies.</summary>
    public int Impressions => Sides.Count * Copies;
}
