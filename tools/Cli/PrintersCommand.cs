using System.Globalization;
using PrinterApp.Devices.Finding;
using PrinterApp.Devices.Identity;
using PrinterApp.Devices.Registry;
using PrinterApp.Discovery.Mdns;
using PrinterApp.Discovery.Probing;
using PrinterApp.Storage.Files;
using PrinterApp.WindowsPlatform.Network;

namespace PrinterApp.Cli;

/// <summary>Keeps printers in a folder, and finds them again.</summary>
internal sealed class PrintersCommand(PrinterRegistry registry, PrinterFinder finder)
{
    public static PrintersCommand In(string folder, bool isLoopback) => new(
        new(new DataFolder(folder), ex => Console.Error.WriteLine(Printable.Line(ex.Message))),
        new(address => new AddressSource(address), [new MdnsSource(isLoopback ? MdnsOptions.LoopbackOnly : new())], OperatingSystem.IsWindows() ? new ArpMacAddressReader() : null, (_, ex) => DeviceLookup.ShowFailure(ex)));

    public int List()
    {
        foreach (var (printer, index) in registry.Printers.Select((p, i) => (p, i))) Show($"{index + 1}. {printer.Name}", printer);
        return 0;
    }

    public async Task<int> AddAsync(DeviceAddress address, CancellationToken cancellationToken)
    {
        var devices = await DeviceLookup.AskAsync(address, cancellationToken);
        foreach (var device in devices)
        {
            var printer = registry.Add(device, await finder.IdentifyAsync(device, cancellationToken));
            await ReadCapabilitiesAsync(printer, cancellationToken);
            Show($"Kept: {printer.Name}", registry.Find(printer.Id) ?? printer);
        }
        return devices.Count > 0 ? 0 : 1;
    }

    /// <summary>Looks for each printer; its new address is kept only when it is surely the same.</summary>
    public async Task<int> CheckAsync(CancellationToken cancellationToken)
    {
        var isAllFound = true;
        foreach (var printer in registry.Printers)
        {
            var result = await finder.FindAsync(printer, cancellationToken);
            Console.WriteLine(Printable.Line($"{printer.Name}: {result.Status}{(result.Device is null ? "" : $" at {string.Join(", ", result.Device.Addresses)}")}"));
            isAllFound &= result.Status == FindStatus.Found;
            if (result is not { Status: FindStatus.Found, Device: { } device, Identity: { } identity }) continue;
            registry.Update(printer.Id, device, identity);
            await ReadCapabilitiesAsync(registry.Find(printer.Id)!, cancellationToken);
        }
        return isAllFound ? 0 : 1;
    }

    private async Task ReadCapabilitiesAsync(RegisteredPrinter printer, CancellationToken cancellationToken)
    {
        if (printer.Hosts.FirstOrDefault() is not { } host) return;
        var read = await CapabilitiesCommand.ReadAsync(host, printer.Services, printer.Capabilities, cancellationToken);
        registry.SetCapabilities(printer.Id, _ => read);
    }

    private static void Show(string title, RegisteredPrinter printer)
    {
        string[] lines =
        [
            $"{title} - {printer.Identity.Model ?? "(unknown model)"}",
            $"  known by   {KnownBy(printer.Identity)}",
            $"  last seen  {string.Join(", ", printer.Hosts)}, {printer.SeenAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)}",
            $"  knows      {printer.Capabilities.Effective.Count()} capabilities",
        ];
        foreach (var line in lines) Console.WriteLine(Printable.Line(line));
    }

    private static string KnownBy(DeviceIdentity identity) =>
        !identity.IsUnique ? "(nothing)" : string.Join(", ", new[]
        {
            identity.Uuid is null ? null : "uuid",
            identity.SerialNumber is null ? null : "serial number",
            identity.MacAddress is null ? null : "mac address",
        }.OfType<string>());
}
