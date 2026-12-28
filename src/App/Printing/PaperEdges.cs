using System.Globalization;
using PrinterApp.Devices.Capabilities;
using PrinterApp.Printing.Settings;

namespace PrinterApp.App.Printing;

/// <summary>The edges of the paper that a printer leaves white.</summary>
internal static class PaperEdges
{
    public static bool CanBeZero(CapabilitySet printer) => Sides(printer).All(side => side.Contains(0));

    /// <returns>Null when the printer does not tell them.</returns>
    public static PaperMargins? Of(CapabilitySet printer, bool isBorderless)
    {
        var sides = Sides(printer);
        if (sides.Any(side => side.Count == 0)) return null;
        if (isBorderless && CanBeZero(printer)) return new(0, 0, 0, 0);
        // Several values on a side: 0 is for borderless printing, the others for the usual one.
        var edges = sides.Select(side => side.Where(v => v > 0).DefaultIfEmpty(0).Min()).ToList();
        return new(edges[0], edges[1], edges[2], edges[3]);
    }

    /// <summary>Left, top, right, bottom.</summary>
    private static List<List<int>> Sides(CapabilitySet printer) =>
    [
        .. new[] { CapabilityIds.PrintMarginLeft, CapabilityIds.PrintMarginTop, CapabilityIds.PrintMarginRight, CapabilityIds.PrintMarginBottom }
            .Select(id => (printer[id]?.Values ?? [])
                .Select(v => int.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out var margin) ? margin : -1)
                .Where(margin => margin >= 0).ToList()),
    ];
}
