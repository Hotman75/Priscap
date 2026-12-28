using System.Globalization;
using System.Text.Json;
using PrinterApp.Devices.Capabilities;
using PrinterApp.Discovery;
using PrinterApp.Discovery.Probing;

namespace PrinterApp.Cli;

/// <summary>Shows what a device can do, who says it, and how sure it is.</summary>
internal static class CapabilitiesCommand
{
    public static async Task<int> RunAsync(DeviceAddress address, bool json, CancellationToken cancellationToken)
    {
        var devices = await DeviceLookup.AskAsync(address, cancellationToken);
        if (devices.Count == 0) return 1;
        foreach (var device in devices)
        {
            var capabilities = await ReadAsync(address.Host, device.Services, CapabilitySet.Empty, cancellationToken);
            if (json) Console.WriteLine(Printable.Json(JsonSerializer.Serialize(capabilities.Effective, CliJson.Options)));
            else foreach (var line in Lines(capabilities)) Console.WriteLine(Printable.Line(line));
        }
        return 0;
    }

    internal static async Task<CapabilitySet> ReadAsync(
        string host, IReadOnlyList<DiscoveredService> services, CapabilitySet known, CancellationToken cancellationToken)
    {
        foreach (var source in CapabilitySources.For(host, services))
        {
            if (await source.ReadAsync(cancellationToken) is { } reading) known = known.WithReading(source.Kind, reading);
            else Console.Error.WriteLine($"No answer over {source.Kind}.");
        }
        return known;
    }

    internal static IEnumerable<string> Lines(CapabilitySet capabilities) => capabilities.Effective.Select(c =>
        string.Create(CultureInfo.InvariantCulture, $"{c.Id,-30} {c.Source}, {c.Evidence}, {c.SeenAt:yyyy-MM-dd}{(c.Firmware is null ? "" : $", firmware {c.Firmware}")}: {string.Join(", ", c.Values)}"));
}
