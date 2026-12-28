using System.Net;
using System.Net.NetworkInformation;
using PrinterApp.Devices.Capabilities;
using PrinterApp.Devices.Identity;
using PrinterApp.Discovery;

namespace PrinterApp.Devices.Registry;

/// <summary>
/// The content of the file. Choices are texts: one that this version does not know, written by a later
/// one, is left aside without losing the rest.
/// </summary>
internal sealed record PrinterFile(IReadOnlyList<PrinterFile.Printer?>? Printers)
{
    internal sealed record Printer(
        Guid Id, string? Name, string? Model, Guid? Uuid, string? SerialNumber, string? MacAddress, string? HostName,
        IReadOnlyList<string>? Addresses, IReadOnlyList<Service?>? Services, DateTimeOffset AddedAt, DateTimeOffset SeenAt,
        IReadOnlyList<Claim?>? Capabilities, bool? HasInk = null)
    {
        /// <summary>Leaves out the private data.</summary>
        public override string ToString() => $"{nameof(Printer)} {Model}";
    }

    internal sealed record Service(string? Type, int Port, string? Path);

    internal sealed record Claim(string? Id, IReadOnlyList<string>? Values, string? Source, string? Evidence, DateTimeOffset SeenAt, string? Firmware);

    public static PrinterFile Of(IReadOnlyList<RegisteredPrinter> printers) => new([.. printers.Select(Of)]);

    public IReadOnlyList<RegisteredPrinter> ToPrinters() => [.. (Printers ?? []).OfType<Printer>().Where(p => p.Id != Guid.Empty).DistinctBy(p => p.Id).Select(Read)];

    private static Printer Of(RegisteredPrinter p) => new(
        p.Id, p.Name, p.Identity.Model, p.Identity.Uuid, p.Identity.SerialNumber, p.Identity.MacAddress?.ToString(), p.HostName,
        [.. p.Addresses.Select(a => a.ToString())],
        [.. p.Services.Select(s => new Service(s.Type.ToString(), s.Port, s.Path))],
        p.AddedAt, p.SeenAt,
        [.. p.Capabilities.All.Select(c => new Claim(c.Id, c.Values, c.Source.ToString(), c.Evidence.ToString(), c.SeenAt, c.Firmware))],
        p.HasInk);

    private static RegisteredPrinter Read(Printer p) =>
        new(p.Id, p.Name ?? "", new(p.Model, p.Uuid, p.SerialNumber, PhysicalAddress.TryParse(p.MacAddress, out var mac) && mac.GetAddressBytes().Length > 0 ? mac : null), p.AddedAt)
        {
            HostName = p.HostName,
            Addresses = [.. (p.Addresses ?? []).Select(a => IPAddress.TryParse(a, out var address) ? address : null).OfType<IPAddress>()],
            Services = [.. (p.Services ?? []).OfType<Service>().Select(Read).OfType<DiscoveredService>()],
            SeenAt = p.SeenAt,
            HasInk = p.HasInk,
            Capabilities = new((p.Capabilities ?? []).OfType<Claim>().Select(Read).OfType<Capability>()),
        };

    private static DiscoveredService? Read(Service s) =>
        Named<ServiceType>(s.Type) is { } type && s.Port is > 0 and <= ushort.MaxValue ? new(type, s.Port, s.Path, DiscoveredService.NoText) : null;

    private static Capability? Read(Claim c) =>
        c is { Id: not null, Values: not null } && Named<CapabilitySource>(c.Source) is { } source && Named<CapabilityEvidence>(c.Evidence) is { } evidence
            ? new(c.Id, c.Values, source, evidence, c.SeenAt, c.Firmware)
            : null;

    private static T? Named<T>(string? text) where T : struct, Enum => Enum.TryParse<T>(text, ignoreCase: true, out var value) && Enum.IsDefined(value) ? value : null;
}
