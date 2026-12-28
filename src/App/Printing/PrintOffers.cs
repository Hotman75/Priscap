using System.Globalization;
using PrinterApp.App.Printers;
using PrinterApp.Bridge.Contract;
using PrinterApp.Devices.Capabilities;
using PrinterApp.Layout;
using PrinterApp.Printing.Recipes;
using PrinterApp.Printing.Settings;

namespace PrinterApp.App.Printing;

/// <summary>Lists what can be chosen for a printer, from what it announces and what was measured on its model.</summary>
internal static class PrintOffers
{
    private const string A4 = "iso_a4_210x297mm", Letter = "na_letter_8.5x11in", AutomaticTray = "auto";

    /// <summary>For a printer that does not tell its sizes.</summary>
    private static readonly string[] UsualPapers = [A4, "iso_a5_148x210mm", Letter];

    /// <param name="printer">With what is known of its model.</param>
    public static PrintOffer Of(CapabilitySet printer)
    {
        var papers = Papers(Values(CapabilityIds.PrintPaperSizes));
        if (papers.Count == 0) papers = Papers(UsualPapers);
        IReadOnlyList<string> types = Values(CapabilityIds.PrintPaperTypes) is { Count: > 0 } announced ? announced : [PaperChoice.Plain];
        var colors = ColorRecipes.For(printer).Select(r => new ColorOffer(HealthReport.Same<ColorChoice>(r.Color), HealthReport.Same<ProofLevel>(r.Evidence))).ToList();

        return new(
            papers,
            types,
            [.. Values(CapabilityIds.PrintTrays).Where(t => t != AutomaticTray)],
            colors,
            Sides(),
            Qualities(),
            MostCopies(),
            PaperEdges.CanBeZero(printer),
            LayoutSettings.PagesPerSheetChoices,
            new(
                UsualPaper(papers), types.Contains(PaperChoice.Plain) ? PaperChoice.Plain : types[0], null,
                colors.Any(c => c.Color == ColorChoice.Color) ? ColorChoice.Color : ColorChoice.BlackAndWhite,
                SidesChoice.OneSided, QualityChoice.Normal, 1, true, "", 1,
                OrientationChoice.Automatic, ScalingChoice.ShrinkToFit, 100, false, InkSavingChoice.None));

        IReadOnlyList<string> Values(string id) => printer[id]?.Values ?? [];

        List<SidesChoice> Sides()
        {
            List<SidesChoice> sides = [SidesChoice.OneSided];
            if (Values(CapabilityIds.PrintSides).Contains("two-sided-long-edge")) sides.Add(SidesChoice.TwoSidedLongEdge);
            if (Values(CapabilityIds.PrintSides).Contains("two-sided-short-edge")) sides.Add(SidesChoice.TwoSidedShortEdge);
            return sides;
        }

        List<QualityChoice> Qualities()
        {
            var qualities = Enum.GetValues<QualityChoice>().Where(q => Values(CapabilityIds.PrintQualities).Contains(q.ToString().ToLowerInvariant())).ToList();
            return qualities.Contains(QualityChoice.Normal) ? qualities : [QualityChoice.Normal];
        }

        // The app repeats the pages itself for a printer that makes no copies.
        int MostCopies() => Values(CapabilityIds.PrintCopies) is [var range, ..]
            && int.TryParse(range.Split('-')[^1], NumberStyles.None, CultureInfo.InvariantCulture, out var most) && most > 1 ? most : 99;
    }

    private static List<PaperSize> Papers(IEnumerable<string> names) => [.. names.Distinct().Select(PaperNames.Read).OfType<PaperSize>()];

    /// <summary>The default of the printer is that of its factory: the country says more.</summary>
    private static string UsualPaper(List<PaperSize> papers)
    {
        var usual = RegionInfo.CurrentRegion.IsMetric ? A4 : Letter;
        return (papers.Find(p => p.Id == usual) ?? papers.Find(p => p.Id is A4 or Letter) ?? papers[0]).Id;
    }
}
