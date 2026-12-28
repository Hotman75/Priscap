using System.Globalization;
using PrinterApp.App.Documents;
using PrinterApp.App.Printers;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Devices.Capabilities;
using PrinterApp.Documents;
using PrinterApp.Imaging.Ink;
using PrinterApp.Layout;
using PrinterApp.Printing.Recipes;
using PrinterApp.Printing.Settings;
using PrinterApp.Raster;

namespace PrinterApp.App.Printing;

/// <summary>Turns the choices of the user into sheets. The preview and the printer get the same ones.</summary>
internal static class PrintPlanner
{
    private const double HundredthsPerMillimeter = 100;

    /// <param name="printer">With what is known of its model.</param>
    /// <exception cref="BridgeException">The choices cannot be followed.</exception>
    public static PlannedPrint Plan(IOpenDocument document, PrintChoices choices, CapabilitySet printer, CancellationToken cancellationToken)
    {
        var offer = PrintOffers.Of(printer);
        Check(choices, offer);
        var pages = Pages(choices.Pages, document.PageCount);
        var recipe = RecipeBuilder.Build(Settings(choices, printer), printer) ?? throw new BridgeException(BridgeErrorCodes.NoPrintFormat);
        var layout = new LayoutSettings
        {
            Sheet = recipe.Settings.Paper.Format,
            Orientation = HealthReport.Same<PageOrientation>(choices.Orientation),
            Scaling = HealthReport.Same<PageScaling>(choices.Scaling),
            ScalePercent = choices.Scaling == ScalingChoice.Custom ? choices.ScalePercent : 100,
            PagesPerSheet = choices.PagesPerSheet,
            TwoSided = recipe.Settings.Sides != Sides.OneSided,
        };
        return new(recipe, Arrange(document, pages, layout, cancellationToken), pages.Count);
    }

    /// <summary>Documents printed together never share a sheet: each can be handed to somebody else.</summary>
    private static LayoutPlan Arrange(IOpenDocument document, IReadOnlyList<int> pages, LayoutSettings layout, CancellationToken cancellationToken)
    {
        if (document is not JoinedDocument joined) return LayoutPlanner.Plan(pages, document.GetPageSize, layout, cancellationToken);
        var plans = Runs(pages, joined.PartOf).Select(run => LayoutPlanner.Plan(run, document.GetPageSize, layout, cancellationToken)).ToList();
        return plans[0] with { Sheets = [.. plans.SelectMany(p => p.Sheets)] };
    }

    /// <summary>Cuts the pages wherever the next one comes from another document.</summary>
    private static List<List<int>> Runs(IReadOnlyList<int> pages, Func<int, int> partOf)
    {
        var runs = new List<List<int>>();
        var last = -1;
        foreach (var page in pages)
        {
            var part = partOf(page);
            if (part != last) runs.Add([]);
            runs[^1].Add(page);
            last = part;
        }
        return runs;
    }

    /// <summary>The interface only offers what is possible: anything else is a mistake, or a printer that has changed.</summary>
    private static void Check(PrintChoices choices, PrintOffer offer)
    {
        if (offer.Papers.All(p => p.Id != choices.Paper)
            || !offer.PaperTypes.Contains(choices.PaperType)
            || (choices.Tray is { } tray && !offer.Trays.Contains(tray))
            || choices.Copies < 1 || choices.Copies > offer.MostCopies
            || !offer.PagesPerSheet.Contains(choices.PagesPerSheet)
            || (choices.Scaling == ScalingChoice.Custom && choices.ScalePercent is < LayoutSettings.SmallestScale or > LayoutSettings.LargestScale))
            throw new BridgeException(BridgeErrorCodes.InvalidRequest);
    }

    private static IReadOnlyList<int> Pages(string text, int count) => PageSelection.Parse(text, count, out var pages) switch
    {
        PageSelectionError.None => pages,
        PageSelectionError.NoSuchPage => throw new BridgeException(
            BridgeErrorCodes.NoSuchPage, new Dictionary<string, string> { ["count"] = count.ToString(CultureInfo.InvariantCulture) }),
        PageSelectionError.TooManyPages => throw new BridgeException(BridgeErrorCodes.TooManyPages),
        _ => throw new BridgeException(BridgeErrorCodes.PagesNotUnderstood),
    };

    private static PrintSettings Settings(PrintChoices choices, CapabilitySet printer)
    {
        var size = PaperNames.Read(choices.Paper)!;
        return new()
        {
            Paper = new((int)Math.Round(size.Width * HundredthsPerMillimeter), (int)Math.Round(size.Height * HundredthsPerMillimeter), choices.PaperType)
            {
                Tray = choices.Tray,
                Margins = PaperEdges.Of(printer, choices.IsBorderless),
            },
            Color = HealthReport.Same<PrintColor>(choices.Color),
            Sides = HealthReport.Same<Sides>(choices.Sides),
            Quality = HealthReport.Same<PrintQuality>(choices.Quality),
            Copies = choices.Copies,
            Collated = choices.IsCollated,
            InkSaving = HealthReport.Same<InkSaving>(choices.InkSaving),
        };
    }
}
