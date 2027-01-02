using PrinterApp.Ipp.Wire;
using PrinterApp.PrinterSim.Announcing;
using PrinterApp.PrinterSim.Documents;
using PrinterApp.PrinterSim.Http;
using PrinterApp.PrinterSim.Jobs;
using PrinterApp.PrinterSim.Models;
using PrinterApp.PrinterSim.Printing;
using PrinterApp.PrinterSim.Scanning;
using PrinterApp.PrinterSim.Scenarios;

namespace PrinterApp.PrinterSim;

/// <summary>One device: a port of this machine, what happens to it now, and the protocols it speaks.</summary>
public sealed class SimulatedDevice : IDisposable
{
    private readonly LoopbackServer _server;
    private readonly List<Func<HttpRequest, CancellationToken, Task<HttpResponse?>>> _routes = [];
    private readonly List<Func<AnnouncedService>> _services = [];
    private readonly List<IdentifyRequest> _identifications = [];
    private readonly IReadOnlyList<Scenario> _scenarios;
    private readonly TimeSpan _reopeningPatience;
    private readonly SecurePages _securePages = new();
    private readonly SemaphoreSlim _oneChange = new(1, 1);
    private volatile Scenario _scenario = Scenario.Normal;
    private volatile int _sleep = HpLedmPages.UsualSleep;
    private volatile string _keySound = HpLedmPages.UsualKeySound;
    private volatile string _language = HpLedmPages.UsualLanguage;

    private SimulatedDevice(string name, int port, IReadOnlyList<Scenario> scenarios, TimeSpan reopeningPatience)
    {
        (Name, _scenarios, _reopeningPatience) = (name, scenarios, reopeningPatience);
        _server = new(port, AnswerAsync);
    }

    /// <summary>
    /// The scenario, and with it the services, changed. No other change of this device starts before the
    /// end of the handlers, which therefore must not wait for one.
    /// </summary>
    public event EventHandler? Changed;

    public string Name { get; }

    /// <summary>The same as long as the device exists, even when it is offline.</summary>
    public int Port => _server.Port;

    public Uri Address => _server.BaseAddress;

    public bool IsOnline => _server.IsListening;

    public Scenario Scenario => _scenario;

    /// <summary>What the device announces on the network: nothing when it is offline.</summary>
    public IReadOnlyList<AnnouncedService> Services => IsOnline ? [.. _services.Select(s => s())] : [];

    /// <summary>The jobs of a printer; null for a scanner.</summary>
    public PrintQueue? PrintQueue { get; private set; }

    /// <summary>What a printer received; null for a scanner.</summary>
    public DocumentTray? Printed { get; private set; }

    /// <summary>The times a client asked the printer to show itself.</summary>
    public IReadOnlyList<IdentifyRequest> Identifications
    {
        get { lock (_identifications) return [.. _identifications]; }
    }

    /// <summary>A printer with nothing particular.</summary>
    /// <param name="folder">Where to write the received documents, if they must be kept.</param>
    public static SimulatedDevice GenericPrinter(int port, SimulatorTiming timing, string? folder = null)
    {
        var device = new SimulatedDevice("printer", port, [.. Scenario.All.Where(s => s != Scenario.FeederMisfeed)], timing.ReopenedPort);
        device.AddPrinter(new GenericPrinter(), timing, folder);
        return device;
    }

    /// <summary>A printer with a scanner, of no particular brand: it only speaks the standard protocols.</summary>
    public static SimulatedDevice GenericAllInOne(int port, SimulatorTiming timing, string? folder = null)
    {
        var device = new SimulatedDevice("all-in-one", port, Scenario.All, timing.ReopenedPort);
        device.AddPrinter(new GenericPrinter(), timing, folder);
        device.AddScanner(ScannerModel.OfGenericPrinter(), timing, () => null);
        return device;
    }

    /// <summary>A printer and scanner replayed from recordings of the real one.</summary>
    public static SimulatedDevice HpOfficejet5740(int port, SimulatorTiming timing, string? folder = null)
    {
        var device = new SimulatedDevice("hp", port, [.. Scenario.All.Where(s => s != Scenario.Unfamiliar)], timing.ReopenedPort);
        var model = new HpOfficejet5740Printer();
        device.AddPrinter(model, timing, folder);
        device.AddScanner(ScannerModel.HpOfficejet5740(), timing,
            () => model.Attributes(Scenario.Normal, device.Port)["printer-dns-sd-name"][0].ToString());
        device._routes.Add((request, _) => Task.FromResult(device.TakeConfirmation(request)));
        device._routes.Add((request, _) => Task.FromResult(device.TakeSetting(request)));
        device._routes.Add((request, _) => Task.FromResult(HpLedmPages.Answer(request, device.Scenario, device.Port, device._sleep, device._keySound, device._language)));
        device._routes.Add((request, _) => Task.FromResult(HpPictures.Answer(request)));
        return device;
    }

    /// <summary>A scanner with three sheets in its feeder. It has no ink.</summary>
    public static SimulatedDevice GenericScanner(int port, SimulatorTiming timing)
    {
        var device = new SimulatedDevice("scanner", port, [.. Scenario.All.Where(s => s != Scenario.InkLow && s != Scenario.FeederMisfeed && s != Scenario.Unfamiliar && !s.IsAboutPage)], timing.ReopenedPort);
        device.AddScanner(ScannerModel.Generic(), timing, () => null);
        return device;
    }

    public bool Supports(Scenario scenario) => _scenarios.Contains(scenario);

    /// <summary>Opens the port, even for a device that starts offline: this is how it gets its number.</summary>
    public async Task StartAsync(Scenario? scenario = null)
    {
        _server.Start();
        await ChangeAsync(scenario ?? Scenario.Normal);
    }

    /// <exception cref="ArgumentException">This cannot happen to this device.</exception>
    /// <exception cref="System.Net.Sockets.SocketException">
    /// Another program took the port while the device was offline. The device then stays as it was.
    /// </exception>
    public async Task ChangeAsync(Scenario scenario)
    {
        if (!Supports(scenario)) throw new ArgumentException($"\"{scenario.Name}\" cannot happen to \"{Name}\".", nameof(scenario));
        await _oneChange.WaitAsync();
        try
        {
            await ApplyAsync(scenario);
            Changed?.Invoke(this, EventArgs.Empty);
        }
        finally
        {
            _oneChange.Release();
            PrintQueue?.Wake();
        }
    }

    public void Dispose()
    {
        _server.Dispose();
        _securePages.Dispose();
        PrintQueue?.Dispose();
        _oneChange.Dispose();
    }

    private async Task ApplyAsync(Scenario scenario)
    {
        var previous = _scenario;
        _scenario = scenario; // before the port opens: the first answer already follows it
        try
        {
            if (scenario.IsOffline) _server.Stop();
            else await _server.RestartAsync(_reopeningPatience);
            if (scenario == Scenario.PageSecure) await _securePages.OpenAsync(_reopeningPatience);
            else _securePages.Close();
        }
        catch
        {
            _scenario = previous;
            throw;
        }
    }

    private void AddPrinter(IPrinterModel model, SimulatorTiming timing, string? folder)
    {
        Printed = new(folder is null ? null : Path.Combine(folder, Name));
        PrintQueue = new(Printed.Deliver, () => model.IsStoppedBy(_scenario), timing.PrintedPage ?? model.PageTime, timing.OpenJob);
        var context = new PrinterContext(model, PrintQueue, () => _scenario, () => Port);
        var endpoint = new IppEndpoint(context, new(context, Record), new(context), new(context));
        _routes.Add((request, _) => Task.FromResult(request.Path == IppEndpoint.Path ? endpoint.Answer(request) : null));
        _routes.Add((request, _) => Task.FromResult(DevicePages.Answer(request, _scenario, Port, _securePages.Address)));
        _services.Add(() => PrinterAnnouncement.Describe(context.Attributes(), Port));
    }

    private void AddScanner(ScannerModel model, SimulatorTiming timing, Func<string?> name)
    {
        var queue = new ScanQueue(timing.ScannedPage ?? model.PageTime, timing.ForgottenScan);
        _routes.Add(new EsclEndpoint(model, queue, () => _scenario, () => Address).AnswerAsync);
        _services.Add(() => ScannerAnnouncement.Describe(model.Capabilities, name(), Port));
    }

    private void Record(IdentifyRequest request)
    {
        lock (_identifications) _identifications.Add(request);
    }

    /// <summary>The port stays open: only what the device says changes.</summary>
    private HttpResponse? TakeConfirmation(HttpRequest request)
    {
        if (!HpLedmPages.IsConfirmation(request, _scenario)) return null;
        _scenario = Scenario.InkConfirmed;
        PrintQueue?.Wake();
        return new(200);
    }

    private HttpResponse? TakeSetting(HttpRequest request)
    {
        if (HpLedmPages.SleepAsked(request) is { } minutes) _sleep = minutes;
        else if (HpLedmPages.KeySoundAsked(request) is { } level) _keySound = level;
        else if (HpLedmPages.LanguageAsked(request) is { } language) _language = language;
        else return null;
        return new(200);
    }

    private async Task<HttpResponse> AnswerAsync(HttpRequest request, CancellationToken cancel)
    {
        foreach (var route in _routes)
        {
            if (await route(request, cancel) is { } response) return response;
        }
        return HttpResponse.Text(404, "This path is not simulated.");
    }
}
