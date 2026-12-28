using PrinterApp.Printing.Settings;

namespace PrinterApp.Printing.Recipes;

/// <summary>How to obtain one of the choices of color from a printer.</summary>
/// <param name="Mode">The value of print-color-mode. Null when the printer announces none.</param>
/// <param name="Format">The only format that gives this result. Null when any does.</param>
/// <param name="NamesPaperType">False when naming the paper would change the inks that are used.</param>
public sealed record ColorRecipe(PrintColor Color, string? Mode, RecipeEvidence Evidence, PrintFormat? Format = null, bool NamesPaperType = true)
{
    public bool IsGray => Color != PrintColor.Color;
}
