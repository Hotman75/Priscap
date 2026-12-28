using PrinterApp.Devices.Capabilities;
using PrinterApp.Printing.Settings;

namespace PrinterApp.Printing.Recipes;

/// <summary>
/// IPP has no word for "this cartridge only". What the printer does depends on the color mode, but also on the format
/// and on the paper: these recipes come from ink levels read before and after real pages.
/// </summary>
public static class ColorRecipes
{
    private const string Monochrome = "monochrome", ProcessMonochrome = "process-monochrome";

    /// <summary>Every choice the printer offers, in the order in which to show them.</summary>
    public static IReadOnlyList<ColorRecipe> For(CapabilitySet printer)
    {
        ArgumentNullException.ThrowIfNull(printer);
        var modes = printer[CapabilityIds.PrintColorModes]?.Values ?? [];
        var recipes = new List<ColorRecipe>();
        if (modes.Count == 0)
        {
            // The gray pixels are then all that asks for black and white.
            if (HasColorRaster(printer)) recipes.Add(new(PrintColor.Color, null, RecipeEvidence.Unverified));
            recipes.Add(new(PrintColor.BlackAndWhite, null, RecipeEvidence.Unverified));
            return recipes;
        }

        var color = modes.Contains("color") ? "color" : modes.Contains("auto") && HasColorRaster(printer) ? "auto" : null;
        var gray = modes.Contains(ProcessMonochrome) ? ProcessMonochrome : modes.Contains(Monochrome) ? Monochrome : null;
        if (color is not null) recipes.Add(new(PrintColor.Color, color, RecipeEvidence.Announced));
        recipes.Add(new(PrintColor.BlackAndWhite, gray, gray is null ? RecipeEvidence.Unverified : RecipeEvidence.Announced));
        if (color is null || !modes.Contains(Monochrome)) return recipes;

        Add(new(PrintColor.BlackInkOnly, Monochrome, RecipeEvidence.Unverified), CapabilityIds.PrintBlackInkOnly);
        if (Formats(printer).Contains(PrintFormat.Jpeg.MimeType()))
            Add(new(PrintColor.ColorInksOnly, Monochrome, RecipeEvidence.Unverified, PrintFormat.Jpeg, NamesPaperType: false), CapabilityIds.PrintColorInksOnly);
        return recipes;

        void Add(ColorRecipe recipe, string trial)
        {
            switch (printer[trial]?.Evidence)
            {
                case CapabilityEvidence.Refuted: break;
                case CapabilityEvidence.Measured: recipes.Add(recipe with { Evidence = RecipeEvidence.Measured }); break;
                case CapabilityEvidence.Reported: recipes.Add(recipe with { Evidence = RecipeEvidence.Reported }); break;
                default: recipes.Add(recipe); break;
            }
        }
    }

    internal static IReadOnlyList<string> Formats(CapabilitySet printer) => printer[CapabilityIds.PrintFormats]?.Values ?? [];

    private static bool HasColorRaster(CapabilitySet printer) =>
        printer[CapabilityIds.PrintRasterTypes]?.Values.Contains("srgb_8") == true
        || printer[CapabilityIds.PrintAppleRaster]?.Values.Contains("SRGB24", StringComparer.OrdinalIgnoreCase) == true;
}
