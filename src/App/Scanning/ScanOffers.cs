using PrinterApp.App.Printers;
using PrinterApp.Bridge.Contract;
using PrinterApp.Devices.Capabilities;
using PrinterApp.Scanning;

namespace PrinterApp.App.Scanning;

/// <summary>Lists what can be chosen for a scanner, from what it announces.</summary>
internal static class ScanOffers
{
    /// <summary>Sharp enough to read and to print again, and quick.</summary>
    private const int UsualResolution = 300;

    /// <returns>Null when the scanner announces no source that the app knows.</returns>
    public static ScanOffer? Of(CapabilitySet scanner)
    {
        List<ScanSourceOffer> sources = [.. ScanTicketBuilder.Sources(scanner).Select(s => new ScanSourceOffer(
            HealthReport.Same<ScanSourceChoice>(s),
            [.. ScanTicketBuilder.Resolutions(scanner, s).Order()],
            [.. ScanTicketBuilder.Colors(scanner, s).Select(c => HealthReport.Same<ScanColorChoice>(c))]))];
        if (sources.Count == 0) return null;

        var resolution = sources[0].Resolutions.OrderBy(r => Math.Abs(r - UsualResolution)).FirstOrDefault(UsualResolution);
        var color = sources[0].Colors is { Count: > 0 } colors && !colors.Contains(ScanColorChoice.Color) ? ScanColorChoice.Gray : ScanColorChoice.Color;
        return new(sources, new(null, ScanContentChoice.Document, color, resolution, ScanSizeChoice.Automatic));
    }
}
