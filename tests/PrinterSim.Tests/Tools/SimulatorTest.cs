using PrinterApp.PrinterSim;

namespace PrinterApp.PrinterSim.Tests;

/// <summary>A new simulator for each test, on free ports and faster than real devices.</summary>
public abstract class SimulatorTest : IAsyncLifetime
{
    /// <summary>Long enough for a test to act while a job of many copies is printed.</summary>
    protected static SimulatorTiming Fast { get; } = new()
    {
        PrintedPage = TimeSpan.FromMilliseconds(20),
        ScannedPage = TimeSpan.FromMilliseconds(100),
    };

    protected Simulator Simulator { get; } = new(SimulatorPorts.Free, Fast);

    protected HttpClient Http { get; } = new() { Timeout = TimeSpan.FromSeconds(20) };

    protected static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public virtual async ValueTask InitializeAsync() => await Simulator.StartAsync();

    public ValueTask DisposeAsync()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
        return ValueTask.CompletedTask;
    }

    protected virtual void Dispose(bool isDisposing)
    {
        Http.Dispose();
        Simulator.Dispose();
    }

    protected IppTestClient Client(string device) => new(Http, Simulator.Devices.Single(d => d.Name == device).Address);
}
