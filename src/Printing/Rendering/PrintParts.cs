using PrinterApp.Layout;
using PrinterApp.Printing.Recipes;
using PrinterApp.Raster;

namespace PrinterApp.Printing.Rendering;

/// <summary>Divides a print into jobs, and the copies between the printer and the app.</summary>
internal static class PrintParts
{
    public static IReadOnlyList<PrintPart> Divide(LayoutPlan plan, PrintRecipe recipe)
    {
        // Printers disagree on the order of the copies of several sheets: only those of a single one are left to them.
        var copies = recipe.Settings.Copies;
        var byPrinter = plan.Sheets.Count == 1 && copies <= recipe.MostCopies ? copies : 1;
        var sheets = byPrinter == copies ? plan.Sheets : plan.Repeat(copies, recipe.Settings.Collated).Sheets;
        if (sheets.Count == 0) throw new ArgumentException("Nothing to print.", nameof(plan));
        return recipe.Format == PrintFormat.Jpeg
            ? [.. sheets.SelectMany(s => SidesOf(s, isTwoSided: false, mayStopEarly: true)).Select(side => new PrintPart([side], byPrinter))]
            : [new([.. sheets.SelectMany((s, i) => SidesOf(s, recipe.Settings.Sides != Sides.OneSided, byPrinter == 1 && i == sheets.Count - 1))], byPrinter)];
    }

    private static IEnumerable<SheetSide?> SidesOf(PrintedSheet sheet, bool isTwoSided, bool mayStopEarly)
    {
        yield return sheet.Front;
        if (sheet.Back is { Pages.Count: > 0 }) yield return sheet.Back;
        // Without a white back, the front of the next sheet or of the next copy would be printed there.
        else if (isTwoSided && !mayStopEarly) yield return null;
    }
}
