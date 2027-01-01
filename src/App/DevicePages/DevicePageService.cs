using PrinterApp.App.Printers;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Devices.Pages;

namespace PrinterApp.App.DevicePages;

/// <summary>Shows the page a printer makes itself, one at a time, for the settings the app does not have.</summary>
public sealed class DevicePageService : IDisposable
{
    /// <summary>A printer that answers under none of these will not under the others.</summary>
    private const int MostHosts = 2;

    private readonly PrintersService _printers;
    private readonly IDevicePageView _view;
    private readonly TrustedCertificates _trusted;
    private readonly Action<Exception> _report;
    private readonly Lock _gate = new();
    /// <summary>Screens that were left before the request to open them came through.</summary>
    private readonly HashSet<string> _left = [];
    private Opened? _current;
    /// <summary>It may come before the page it is for.</summary>
    private DevicePagePlace? _place;
    private bool _isDisposed;

    internal DevicePageService(PrintersService printers, IDevicePageView view, TrustedCertificates trusted, Action<Exception> report)
    {
        (_printers, _view, _trusted, _report) = (printers, view, trusted, report);
        if (printers.KnownIds is { } known) trusted.KeepOnly(known);
        printers.Removed += trusted.Forget;
    }

    /// <summary>Somebody may be typing in it, or sending an update to the printer.</summary>
    internal bool IsOpen
    {
        get
        {
            lock (_gate) return _current is not null;
        }
    }

    /// <summary>Raised in order, from any thread.</summary>
    internal event Action<DevicePageState>? Changed;

    /// <summary>Starts looking for the page; the same visit again starts over.</summary>
    internal DevicePageState Open(string visit, string printerId)
    {
        var printer = _printers.Find(printerId).Id;
        lock (_gate)
        {
            if (_isDisposed || _left.Remove(visit)) return new(visit, DevicePagePhase.Stopped);
            Leave();
            var opened = _current = new(this, visit, printer);
            _ = FindAsync(opened, printerId, opened.Life.Token);
            return opened.State;
        }
    }

    internal void Place(DevicePagePlace place)
    {
        lock (_gate)
        {
            _place = place;
            if (_current is { Target: not null } current && current.State.Visit == place.Visit) _view.Place(place);
        }
    }

    /// <summary>Accepts the certificate that was refused, for this printer only, and shows the page.</summary>
    internal void Trust(string visit, string certificate)
    {
        lock (_gate)
        {
            if (_current is not { Target: { } target, State.Phase: DevicePagePhase.Unverified } current
                || current.State.Visit != visit || current.State.Certificate != certificate) return;
            try
            {
                _trusted.Set(current.Printer, certificate);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _report(ex);
                throw new BridgeException(BridgeErrorCodes.StorageFailed);
            }
            Tell(current, new(visit, DevicePagePhase.Opening, current.State.Address));
            Show(target);
        }
    }

    internal void Close(string visit)
    {
        lock (_gate)
        {
            if (_current?.State.Visit == visit) Leave();
            else _left.Add(visit);
        }
    }

    internal void CloseAny()
    {
        lock (_gate)
        {
            Leave();
            _left.Clear();
        }
    }

    public void Dispose()
    {
        _printers.Removed -= _trusted.Forget;
        lock (_gate)
        {
            _isDisposed = true;
            Leave();
        }
    }

    private async Task FindAsync(Opened opened, string printerId, CancellationToken cancellationToken)
    {
        // The answer to the command goes first.
        await Task.Yield();
        try
        {
            var printer = await _printers.RecognizeAsync(printerId, cancellationToken);
            // An address that only means something on one of the network cards cannot be written in a browser.
            IReadOnlyList<string> hosts = [.. printer.Hosts.Where(h => !h.Contains('%'))];
            Uri? address = null;
            // They come first. The name was announced by anybody, and leads to one of them: it is of use when there is none.
            var addresses = printer.Addresses.Count;
            foreach (var host in hosts.Take(addresses > 0 ? Math.Min(addresses, MostHosts) : 1))
            {
                address = await new DevicePageFinder(host, printer.Services).FindAsync(cancellationToken);
                if (address is not null) break;
            }
            lock (_gate)
            {
                if (_current != opened) return;
                if (address is null)
                {
                    Tell(opened, opened.State with { Phase = DevicePagePhase.NoAnswer });
                    return;
                }
                opened.Target = new(address, hosts, opened);
                Tell(opened, opened.State with { Address = Written(address) });
                Show(opened.Target);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The screen was left.
        }
        catch (Exception ex)
        {
            if (ex is not BridgeException) _report(ex);
            lock (_gate)
                if (_current == opened) Tell(opened, opened.State with { Phase = DevicePagePhase.NoAnswer });
        }
    }

    private void Show(DevicePageTarget target)
    {
        _view.Open(target);
        if (_place is { } place && place.Visit == _current?.State.Visit) _view.Place(place);
    }

    private void Leave()
    {
        if (_current is not { } current) return;
        _current = null;
        current.Life.Cancel();
        current.Life.Dispose();
        if (current.Target is not null) _view.Close();
    }

    private void Tell(Opened opened, DevicePageState state)
    {
        if (opened.State == state) return;
        opened.State = state;
        Changed?.Invoke(state);
    }

    /// <summary>What follows the path may hold the key of a session, and what comes before the host a password.</summary>
    private static string Written(Uri address) => address.GetComponents(UriComponents.SchemeAndServer | UriComponents.Path, UriFormat.UriEscaped);

    private sealed class Opened(DevicePageService service, string visit, Guid printer) : IDevicePageWatcher
    {
        public Guid Printer { get; } = printer;

        public CancellationTokenSource Life { get; } = new();

        public DevicePageState State { get; set; } = new(visit, DevicePagePhase.Opening);

        public DevicePageTarget? Target { get; set; }

        public bool IsTrusted(string fingerprint) => service._trusted.Of(Printer) == fingerprint;

        public void Shown(Uri address) => Become(new(visit, DevicePagePhase.Shown, Written(address)));

        public void Unverified(string fingerprint)
        {
            lock (service._gate)
            {
                var accepted = service._trusted.Of(Printer);
                Become(State with
                {
                    Phase = DevicePagePhase.Unverified,
                    Certificate = fingerprint,
                    HasNewCertificate = accepted is not null && accepted != fingerprint,
                    Refused = null,
                });
            }
        }

        public void Failed() => End(DevicePagePhase.NoAnswer, null);

        public void Stopped() => End(DevicePagePhase.Stopped, null);

        public void Refused(DevicePageRefusal refusal)
        {
            lock (service._gate)
            {
                // Nothing was shown yet, and nothing else will come.
                if (State.Phase is DevicePagePhase.Opening) End(DevicePagePhase.NoAnswer, refusal);
                else Become(State with { Refused = refusal });
            }
        }

        private void End(DevicePagePhase phase, DevicePageRefusal? refusal) =>
            Become(State with { Phase = phase, Certificate = null, HasNewCertificate = false, Refused = refusal });

        private void Become(DevicePageState state)
        {
            lock (service._gate)
                if (service._current == this) service.Tell(this, state);
        }
    }
}
