using PrinterApp.Devices.Capabilities;
using PrinterApp.Devices.Identity;
using PrinterApp.Discovery;
using PrinterApp.Storage.Files;

namespace PrinterApp.Devices.Registry;

/// <summary>
/// The printers the user keeps, saved at each change. A change that cannot be written throws an
/// <see cref="IOException"/> or an <see cref="UnauthorizedAccessException"/>, and nothing changes.
/// </summary>
public sealed class PrinterRegistry
{
    public const string FileName = "printers.json";

    private const int FormatVersion = 1;

    private readonly VersionedJsonFile<PrinterFile> _file;
    private readonly TimeProvider _clock;
    private readonly Lock _gate = new();

    public IReadOnlyList<RegisteredPrinter> Printers { get; private set; }

    /// <summary>True when there are kept printers that could not be read: <see cref="Printers"/> does not have them yet.</summary>
    public bool IsUnread => _file.IsUnread;

    public event Action<IReadOnlyList<RegisteredPrinter>>? Changed;

    /// <param name="report">Told why the file could not be read.</param>
    public PrinterRegistry(DataFolder folder, Action<Exception> report, TimeProvider? clock = null)
    {
        _file = new(folder.PathOf(FileName), FormatVersion, report);
        _clock = clock ?? TimeProvider.System;
        Printers = Read();
    }

    public RegisteredPrinter? Find(Guid id) => Printers.FirstOrDefault(p => p.Id == id);

    /// <summary>Keeps a device. One that is already there is brought up to date instead, under the name the user gave it.</summary>
    public RegisteredPrinter Add(DiscoveredDevice device, DeviceIdentity identity)
    {
        lock (_gate)
        {
            RetryReading();
            var now = _clock.GetUtcNow();
            var known = Printers.FirstOrDefault(p => p.Identity.Compare(identity) == IdentityMatch.Same) ?? Printers.FirstOrDefault(p => IsSameUnidentified(p, device, identity));
            var printer = (known ?? new(Guid.NewGuid(), device.Name ?? device.Model ?? "", identity, now)).SeenAs(device, identity, now);
            Save(known is null ? [.. Printers, printer] : Replaced(printer));
            return printer;
        }
    }

    /// <summary>Notes where a printer is now. To call only with a device recognized as this one.</summary>
    public void Update(Guid id, DiscoveredDevice device, DeviceIdentity identity) => Change(id, p => p.SeenAs(device, identity, _clock.GetUtcNow()));

    public void Rename(Guid id, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Change(id, p => p with { Name = name.Trim() });
    }

    public void SetCapabilities(Guid id, Func<CapabilitySet, CapabilitySet> change) => Change(id, p => p with { Capabilities = change(p.Capabilities) });

    public void SetHasInk(Guid id, bool hasInk)
    {
        if (Find(id) is { } printer && printer.HasInk != hasInk) Change(id, p => p with { HasInk = hasInk });
    }

    public void Remove(Guid id)
    {
        lock (_gate)
        {
            RetryReading();
            if (Find(id) is not null) Save([.. Printers.Where(p => p.Id != id)]);
        }
    }

    /// <summary>Does nothing when the printer was removed in the meantime.</summary>
    private void Change(Guid id, Func<RegisteredPrinter, RegisteredPrinter> change)
    {
        lock (_gate)
        {
            RetryReading();
            if (Find(id) is { } printer) Save(Replaced(change(printer)));
        }
    }

    private IReadOnlyList<RegisteredPrinter> Read() => _file.Read()?.ToPrinters() ?? [];

    /// <summary>The file may have been locked at the start: writing without its content would lose the printers.</summary>
    private void RetryReading()
    {
        if (!_file.IsUnread) return;
        var printers = Read();
        if (_file.IsUnread) throw new IOException("The kept printers cannot be read.");
        Printers = printers;
        Changed?.Invoke(printers);
    }

    private IReadOnlyList<RegisteredPrinter> Replaced(RegisteredPrinter printer) => [.. Printers.Select(p => p.Id == printer.Id ? printer : p)];

    private void Save(IReadOnlyList<RegisteredPrinter> printers)
    {
        _file.Write(PrinterFile.Of(printers));
        Printers = printers;
        // Announced before the next change can start, so that listeners always end on the last one.
        Changed?.Invoke(printers);
    }

    /// <summary>Two devices that tell nothing about themselves are only the same if all the rest is.</summary>
    private static bool IsSameUnidentified(RegisteredPrinter printer, DiscoveredDevice device, DeviceIdentity identity) =>
        printer.Identity.Compare(identity) == IdentityMatch.Unknown && !printer.Identity.IsUnique && !identity.IsUnique
        && string.Equals(printer.Identity.Model, identity.Model, StringComparison.OrdinalIgnoreCase)
        && printer.Addresses.Intersect(device.Addresses).Any()
        && printer.Services.Any(s => device.Services.Any(d => (d.Type, d.Port) == (s.Type, s.Port)));
}
