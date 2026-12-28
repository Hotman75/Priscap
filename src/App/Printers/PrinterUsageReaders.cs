using PrinterApp.Devices.Registry;
using PrinterApp.Devices.Usage;

namespace PrinterApp.App.Printers;

internal static class PrinterUsageReaders
{
    /// <summary>Null when no address is known.</summary>
    public static PrinterUsageReader? UsageReader(this RegisteredPrinter printer) =>
        printer.Hosts.FirstOrDefault() is { } host ? new(host, printer.Identity.Model, printer.Services) : null;
}
