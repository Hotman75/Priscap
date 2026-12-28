using PrinterApp.Layout;
using PrinterApp.Printing.Recipes;

namespace PrinterApp.App.Printing;

/// <param name="Plan">For one copy.</param>
/// <param name="PageCount">Pages of the document in one copy.</param>
internal sealed record PlannedPrint(PrintRecipe Recipe, LayoutPlan Plan, int PageCount);
