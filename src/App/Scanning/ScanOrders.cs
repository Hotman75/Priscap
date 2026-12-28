using System.Globalization;
using PrinterApp.App.Printers;
using PrinterApp.Bridge.Contract;
using PrinterApp.Scanning;

namespace PrinterApp.App.Scanning;

/// <summary>Turns the choices of the user into the settings of a scan.</summary>
internal static class ScanOrders
{
    public static ScanSettings Settings(ScanChoices choices, ScanSourceChoice source) => new()
    {
        Source = HealthReport.Same<ScanSource>(source),
        Color = HealthReport.Same<ScanColor>(choices.Color),
        Content = HealthReport.Same<ScanContent>(choices.Content),
        Resolution = choices.Resolution,
        Area = Area(choices),
    };

    /// <returns>Null for all that the source sees.</returns>
    private static ScanArea? Area(ScanChoices choices) => choices.Size switch
    {
        ScanSizeChoice.A4 => ScanArea.A4,
        ScanSizeChoice.Letter => ScanArea.Letter,
        ScanSizeChoice.Whole => null,
        _ when choices.Content == ScanContentChoice.Photo => null,
        _ => RegionInfo.CurrentRegion.IsMetric ? ScanArea.A4 : ScanArea.Letter,
    };
}
