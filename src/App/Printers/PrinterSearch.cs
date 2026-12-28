using PrinterApp.Bridge.Contract;
using PrinterApp.Devices.Identity;
using PrinterApp.Devices.Registry;
using PrinterApp.Discovery;

namespace PrinterApp.App.Printers;

/// <summary>Looks for the printers around, one search at a time.</summary>
public sealed class PrinterSearch(DeviceNetwork network, PrinterRegistry registry, Action<Exception> report) : IDisposable
{
    private readonly Lock _gate = new();
    private Run _run = new(isWide: false) { IsRunning = false };

    /// <summary>Raised in order, one at a time.</summary>
    public event Action<SearchProgress>? Changed;

    public SearchProgress Progress
    {
        get { lock (_gate) return ProgressOf(_run); }
    }

    /// <summary>Replaces the search under way.</summary>
    public void Start(bool isWide)
    {
        var run = new Run(isWide);
        lock (_gate)
        {
            _run.Stop.Cancel();
            _run = run;
            Changed?.Invoke(ProgressOf(run));
        }
        _ = Task.Run(() => RunAsync(run));
    }

    /// <summary>Keeps what was found.</summary>
    public void Stop()
    {
        lock (_gate)
        {
            if (!_run.IsRunning) return;
            _run.Stop.Cancel();
            _run.IsRunning = false;
            Changed?.Invoke(ProgressOf(_run));
        }
    }

    /// <summary>A printer was added or removed.</summary>
    public void Announce()
    {
        lock (_gate) Changed?.Invoke(ProgressOf(_run));
    }

    public DiscoveredDevice? Find(string id)
    {
        lock (_gate) return _run.Known.GetValueOrDefault(id);
    }

    public void Dispose() => _run.Stop.Cancel();

    private async Task RunAsync(Run run)
    {
        try
        {
            IReadOnlyList<IDiscoverySource> sources = run.IsWide ? [.. network.Listen(), .. network.Scan()] : network.Listen();
            await foreach (var devices in new DiscoverySession(sources, (_, ex) => report(ex)).RunAsync(run.Stop.Token))
                Note(run, () => run.Show(devices));
        }
        catch (OperationCanceledException) when (run.Stop.IsCancellationRequested)
        {
            return;
        }
        catch (Exception ex)
        {
            report(ex);
        }
        Note(run, () => run.IsRunning = false);
    }

    /// <summary>A search that was replaced has nothing more to say.</summary>
    private void Note(Run run, Action change)
    {
        lock (_gate)
        {
            if (run != _run || run.Stop.IsCancellationRequested) return;
            change();
            Changed?.Invoke(ProgressOf(run));
        }
    }

    private SearchProgress ProgressOf(Run run) => new(run.IsRunning, run.IsWide, [.. run.Shown.Select(found => new FoundPrinter(
        found.Id, NameOf(found.Device), PrinterAbilities.CanPrint(found.Device.Services), PrinterAbilities.CanScan(found.Device.Services), IsKept(found.Device)))]);

    private bool IsKept(DiscoveredDevice device)
    {
        var identity = DeviceIdentity.Of(device);
        return registry.Printers.Any(p => p.Identity.Compare(identity) switch
        {
            IdentityMatch.Same => true,
            IdentityMatch.Unknown => p.Identity.HasSameModel(identity) && p.Addresses.Intersect(device.Addresses).Any(),
            _ => false,
        });
    }

    private static string NameOf(DiscoveredDevice device) => device.Name ?? device.Model ?? device.HostName ?? AddressOf(device);

    private static string AddressOf(DiscoveredDevice device) => device.Addresses is [var address, ..] ? address.ToString() : "";

    private sealed class Run(bool isWide)
    {
        private readonly Dictionary<string, string> _ids = [];

        public CancellationTokenSource Stop { get; } = new();

        public bool IsWide { get; } = isWide;

        public bool IsRunning { get; set; } = true;

        public IReadOnlyList<(string Id, DiscoveredDevice Device)> Shown { get; private set; } = [];

        /// <summary>Also those that were since merged with another one: the user may have just clicked on them.</summary>
        public Dictionary<string, DiscoveredDevice> Known { get; } = [];

        public void Show(IReadOnlyList<DiscoveredDevice> devices)
        {
            var given = new HashSet<string>();
            Shown = [.. devices.Select(d => (IdOf(d, given), d))];
            foreach (var (id, device) in Shown) Known[id] = device;
        }

        /// <summary>A device may tell who it is only after it was first shown: it keeps the same place in the list.</summary>
        /// <param name="given">Those of the other devices of the list.</param>
        private string IdOf(DiscoveredDevice device, HashSet<string> given)
        {
            string[] keys = [.. new[] { device.Uuid?.ToString(), device.SerialNumber, $"{AddressOf(device)} {device.HostName} {device.Name}" }.OfType<string>()];
            var id = keys.Select(key => _ids.GetValueOrDefault(key)).FirstOrDefault(known => known is not null && !given.Contains(known)) ?? Guid.NewGuid().ToString("N");
            foreach (var key in keys) _ids.TryAdd(key, id);
            given.Add(id);
            return id;
        }
    }
}
