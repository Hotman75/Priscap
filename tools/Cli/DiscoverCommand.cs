using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using PrinterApp.Discovery;
using PrinterApp.Discovery.Mdns;
using PrinterApp.Discovery.Probing;
using PrinterApp.Discovery.Scan;

namespace PrinterApp.Cli;

internal static class DiscoverCommand
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // read in a terminal, never in a web page
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public static async Task<int> RunAsync(DiscoverOptions options, CancellationToken cancellationToken)
    {
        var mdns = (options.Loopback ? MdnsOptions.LoopbackOnly : new()) with { Duration = options.Duration };
        List<IDiscoverySource> sources = [new MdnsSource(mdns)];
        if (options.Address is { } address) sources.AddRange([new AddressSource(address), new MdnsAddressSource(address, mdns)]);
        if (options.Range is { } range) sources.Add(new ScanSource([range]));
        var session = new DiscoverySession(sources, (_, ex) => ShowFailure(ex));
        IReadOnlyList<DiscoveredDevice> devices = [];
        await foreach (var list in session.RunAsync(cancellationToken)) devices = list;

        if (options.Json) Console.WriteLine(ToJson(devices));
        else foreach (var line in devices.SelectMany(Lines)) Console.WriteLine(Printable.Line(line));
        if (devices.Count == 0) Console.Error.WriteLine("No device found.");
        return devices.Count > 0 ? 0 : 1;
    }

    internal static string ToJson(IEnumerable<DiscoveredDevice> devices) => Printable.Json(JsonSerializer.Serialize(devices.Select(Describe), Json));

    private static object Describe(DiscoveredDevice device) => new
    {
        device.Name,
        device.Model,
        device.Uuid,
        device.HostName,
        Addresses = device.Addresses.Select(a => a.ToString()),
        device.Services,
    };

    private static void ShowFailure(Exception failure)
    {
        Console.Error.WriteLine(Printable.Line(failure.Message));
        if (failure is DiscoveryException { Certificate: { } certificate }) Console.Error.WriteLine($"Certificate SHA-256: {certificate.Fingerprint}");
    }

    internal static IEnumerable<string> Lines(DiscoveredDevice device)
    {
        yield return $"{device.Name ?? "(no name)"} - {device.Model ?? "(unknown model)"}";
        yield return $"  uuid       {device.Uuid?.ToString() ?? "(none)"}";
        yield return $"  host       {device.HostName ?? "(none)"}";
        yield return $"  addresses  {string.Join(", ", device.Addresses)}";
        foreach (var service in device.Services)
            yield return $"  {service.Type,-10} port {service.Port}{(service.Path is null ? "" : $", path /{service.Path}")}";
        yield return "";
    }
}
