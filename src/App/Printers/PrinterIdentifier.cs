using PrinterApp.Devices;
using PrinterApp.Devices.Capabilities;
using PrinterApp.Devices.Registry;
using PrinterApp.Ipp.Client;

namespace PrinterApp.App.Printers;

/// <summary>Makes a printer ring, or blink when it cannot ring. Nothing is printed and no setting changes.</summary>
internal static class PrinterIdentifier
{
    private static readonly string[] Preferred = ["sound", "flash", "display"];

    public static bool CanRun(RegisteredPrinter printer) => ActionOf(printer) is not null;

    /// <param name="printer">Just recognized.</param>
    /// <returns>False when the printer did not do it.</returns>
    public static async Task<bool> RunAsync(RegisteredPrinter printer, CancellationToken cancellationToken)
    {
        if (ActionOf(printer) is not { } chosen) return false;
        if (printer.Hosts.FirstOrDefault() is not { } host || ServiceAddresses.Ipp(host, printer.Services) is not { } address) return false;
        using var client = new IppClient(address);
        try
        {
            return (await client.IdentifyPrinterAsync([chosen], cancellationToken: cancellationToken)).IsSuccess;
        }
        catch (IppTransportException)
        {
            return false;
        }
    }

    private static string? ActionOf(RegisteredPrinter printer)
    {
        var known = printer.Capabilities[CapabilityIds.IdentifyActions]?.Values;
        return Preferred.FirstOrDefault(action => known?.Contains(action) == true);
    }
}
