using PrinterApp.App.Documents;
using PrinterApp.App.Work;
using PrinterApp.Bridge.Content;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Phone;

namespace PrinterApp.App.Phone;

/// <summary>Lets a phone in while the code shows, and follows the network meanwhile.</summary>
public sealed class PhoneService : IDisposable
{
    /// <summary>How many times in a row the network can be missing: a Wi-Fi that joins again is away for a moment.</summary>
    private const int MostMisses = 3;

    private readonly PhoneSetup _setup;
    private readonly PrivateFolder _folder;
    private readonly PhoneInbox _inbox;
    private readonly PhoneDesk _desk;
    private readonly Action<Exception> _report;
    private readonly Lock _gate = new();
    /// <summary>Screens that were left before the request to open them came through.</summary>
    private readonly HashSet<string> _left = [];
    private CancellationTokenSource? _watch;
    private string? _visit;
    private PhoneServer? _server;
    private LocalNetwork? _network;
    private PhoneStage _stage = PhoneStage.Off;
    private bool _isNetworkFailing;
    private PhoneCodeDrawing? _code;
    private string? _address;

    internal PhoneService(PhoneSetup setup, string root, WorkService work, ContentStore content, Action<Exception> report)
    {
        (_setup, _report) = (setup, ex => report(PrivateFolder.WithoutNames(ex)));
        _folder = new(root, report);
        _inbox = new(_folder, setup.Pictures, content);
        _desk = new(setup, _inbox, new(work, _folder));
        _inbox.Changed += Tell;
    }

    /// <summary>Raised in order, from any thread.</summary>
    internal event Action<PhoneState>? Changed;

    internal PhoneState State
    {
        get { lock (_gate) return Describe(); }
    }

    /// <summary>What the code says. It holds the secret: never written in the journal.</summary>
    internal string? Address
    {
        get { lock (_gate) return _address; }
    }

    /// <summary>True while a phone may be sending, or while files wait that closing the app would lose.</summary>
    internal bool IsBusy
    {
        get { lock (_gate) return _server is not null || _inbox.Files.Count > 0; }
    }

    /// <summary>Prepares a new code. It shows a moment later: asking Windows about the network takes time.</summary>
    /// <param name="visit">The screen that asks. The commands of the interface can overtake one another.</param>
    internal PhoneState Open(string visit)
    {
        lock (_gate)
        {
            if (_left.Remove(visit)) return Describe();
            StopWatching();
            _visit = visit;
            _stage = PhoneStage.Starting;
            var watch = _watch = new CancellationTokenSource();
            _ = Task.Run(() => WatchAsync(watch.Token));
            return Describe();
        }
    }

    internal void Close(string visit)
    {
        lock (_gate)
        {
            if (visit != _visit)
            {
                _left.Add(visit);
                return;
            }
            CloseAny();
        }
    }

    /// <summary>Whichever screen opened it.</summary>
    internal void CloseAny()
    {
        lock (_gate)
        {
            if (_visit is null) return;
            _visit = null;
            StopWatching();
            _stage = PhoneStage.Off;
            Changed?.Invoke(Describe());
        }
    }

    internal void Remove(string id) => _inbox.Remove(id);

    internal IReadOnlyList<T> Take<T>(int most, Func<string, T> keep) => _inbox.Take(most, keep);

    internal void OpenNetworkSettings()
    {
        try
        {
            _setup.OpenNetworkSettings();
        }
        catch (Exception error)
        {
            _report(error);
            throw new BridgeException(BridgeErrorCodes.SettingsNotOpened);
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            StopWatching();
            _stage = PhoneStage.Off;
        }
        // A file being received is still open: it could not be erased.
        SpinWait.SpinUntil(() => _inbox.Arriving == 0, TimeSpan.FromSeconds(2));
        _folder.Dispose();
    }

    private async Task WatchAsync(CancellationToken stop)
    {
        try
        {
            using var pace = new PeriodicTimer(_setup.Pace);
            var misses = 0;
            do
            {
                var network = FindNetwork();
                misses = network is null ? misses + 1 : 0;
                lock (_gate)
                {
                    if (stop.IsCancellationRequested) return;
                    if (_server is { } server && server.Silence > _setup.Patience)
                    {
                        Shut();
                        _stage = PhoneStage.Expired;
                        Changed?.Invoke(Describe());
                        return;
                    }
                    if (_server is not null && network is null && misses < MostMisses) continue;
                    if (_stage == PhoneStage.Starting || !IsSame(_network, network) || _server is { IsAnswering: false }) Follow(network);
                }
            }
            while (await pace.WaitForNextTickAsync(stop));
        }
        catch (OperationCanceledException)
        {
            // The screen was left.
        }
        catch (Exception ex)
        {
            _report(ex);
            lock (_gate)
            {
                if (stop.IsCancellationRequested) return;
                // Nobody would close it any more. A new code can be asked for.
                Shut();
                _stage = PhoneStage.Expired;
                Changed?.Invoke(Describe());
            }
        }
    }

    private LocalNetwork? FindNetwork()
    {
        try
        {
            var network = _setup.Networks.Find(_setup.Folder);
            _isNetworkFailing = false;
            return network;
        }
        catch (Exception ex)
        {
            // Asked again and again: told once, or the journal would hold nothing else.
            if (!_isNetworkFailing) _report(ex);
            _isNetworkFailing = true;
            return null;
        }
    }

    /// <summary>The address changes with the network: so does the code.</summary>
    private void Follow(LocalNetwork? network)
    {
        Shut();
        _network = network;
        _stage = network switch
        {
            null => PhoneStage.NoNetwork,
            { IsPublic: true } => PhoneStage.PublicNetwork,
            _ => LetIn(network) ? PhoneStage.Ready : PhoneStage.Blocked,
        };
        Changed?.Invoke(Describe());
    }

    private bool LetIn(LocalNetwork network)
    {
        foreach (var door in network.Doors)
        {
            if (PhoneServer.Open(door, _desk, _setup.Limits, network.Holds, _report) is not { } server) continue;
            _server = server;
            _address = $"http://{network.Address}:{door.Port}{server.Path}";
            var code = PhoneCode.Of(_address);
            _code = new(code.Size, code.Outline);
            return true;
        }
        return false;
    }

    private void StopWatching()
    {
        _watch?.Cancel();
        _watch = null;
        Shut();
        _network = null;
    }

    private void Shut()
    {
        _server?.Dispose();
        (_server, _code, _address) = (null, null, null);
    }

    private static bool IsSame(LocalNetwork? before, LocalNetwork? now) =>
        ReferenceEquals(before, now)
        || (before is not null && now is not null && before with { Doors = [] } == now with { Doors = [] } && before.Doors.SequenceEqual(now.Doors));

    private void Tell()
    {
        lock (_gate) Changed?.Invoke(Describe());
    }

    private PhoneState Describe() => new(_stage, _network?.Name ?? "", _code, _inbox.Files, _inbox.Arriving);
}
