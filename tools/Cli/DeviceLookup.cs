using PrinterApp.Discovery;
using PrinterApp.Discovery.Probing;

namespace PrinterApp.Cli;

internal static class DeviceLookup
{
    /// <summary>Asks one address who is there. Shows why when nobody is.</summary>
    public static async Task<IReadOnlyList<DiscoveredDevice>> AskAsync(DeviceAddress address, CancellationToken cancellationToken)
    {
        IReadOnlyList<DiscoveredDevice> devices = [];
        await foreach (var list in new DiscoverySession([new AddressSource(address)], (_, ex) => ShowFailure(ex)).RunAsync(cancellationToken)) devices = list;
        return devices;
    }

    public static void ShowFailure(Exception failure)
    {
        Console.Error.WriteLine(Printable.Line(failure.Message));
        if (failure is DiscoveryException { Certificate: { } certificate }) Console.Error.WriteLine($"Certificate SHA-256: {certificate.Fingerprint}");
    }
}
