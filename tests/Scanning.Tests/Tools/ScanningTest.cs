using PrinterApp.Devices.Capabilities;
using PrinterApp.PrinterSim;
using PrinterApp.PrinterSim.Scenarios;
using PrinterApp.Scanning.Escl;

namespace PrinterApp.Scanning.Tests;

/// <summary>A new simulator for each test, asked for its capabilities as the app does.</summary>
public abstract class ScanningTest : IAsyncLifetime
{
    protected const string Hp = "hp", Generic = "scanner";

    protected Simulator Simulator { get; } = new(SimulatorPorts.Free, new() { ScannedPage = TimeSpan.FromMilliseconds(100), ReopenedPort = TimeSpan.FromSeconds(5) });

    protected static CancellationToken Cancel => TestContext.Current.CancellationToken;

    internal static ScanTiming Fast { get; } = new()
    {
        BetweenAges = TimeSpan.FromMilliseconds(200),
        Connect = TimeSpan.FromSeconds(2),
        Answer = TimeSpan.FromSeconds(5),
        Start = TimeSpan.FromSeconds(5),
        Grace = TimeSpan.FromMilliseconds(600),
        WhileBusy = TimeSpan.FromMilliseconds(300),
        Page = TimeSpan.FromSeconds(10),
        Stall = TimeSpan.FromSeconds(1),
        OutOfReach = TimeSpan.FromMilliseconds(400),
        BetweenChecks = TimeSpan.FromMilliseconds(50),
        LongestRetry = TimeSpan.FromMilliseconds(50),
        Stop = TimeSpan.FromSeconds(3),
    };

    public async ValueTask InitializeAsync() => await Simulator.StartAsync();

    public ValueTask DisposeAsync()
    {
        Simulator.Dispose();
        GC.SuppressFinalize(this);
        return ValueTask.CompletedTask;
    }

    protected Task ChangeAsync(string device, string scenario) => Device(device).ChangeAsync(Scenario.Find(scenario)!);

    protected Uri Address(string device) => new(Device(device).Address, "eSCL");

    protected EsclScanner Scanner(string device) => new(Address(device), Fast);

    protected async Task<CapabilitySet> CapabilitiesAsync(string device) =>
        new(await new EsclCapabilitySource(Address(device)).ReadAsync(Cancel) ?? throw new InvalidOperationException());

    protected async Task<ScanTicket> TicketAsync(string device, ScanSettings settings) =>
        ScanTicketBuilder.Build(settings, await CapabilitiesAsync(device)) ?? throw new InvalidOperationException();

    /// <summary>Scans until the end or the error, whichever comes first.</summary>
    internal static async Task<(IReadOnlyList<ScannedPage> Pages, ScanException? Error)> ScanAsync(EsclScanner scanner, ScanTicket ticket)
    {
        List<ScannedPage> pages = [];
        try
        {
            await foreach (var page in scanner.ScanAsync(ticket, Cancel)) pages.Add(page);
            return (pages, null);
        }
        catch (ScanException ex)
        {
            return (pages, ex);
        }
    }

    private SimulatedDevice Device(string name) => Simulator.Devices.Single(d => d.Name == name);
}
