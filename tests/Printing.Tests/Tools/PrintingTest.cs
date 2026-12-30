using System.Collections.Concurrent;
using PrinterApp.Devices.Capabilities;
using PrinterApp.Documents;
using PrinterApp.Imaging;
using PrinterApp.Ipp.Client;
using PrinterApp.Layout;
using PrinterApp.PrinterSim;
using PrinterApp.PrinterSim.Documents;
using PrinterApp.PrinterSim.Scenarios;
using PrinterApp.Printing.Jobs;
using PrinterApp.Printing.Recipes;
using PrinterApp.Printing.Rendering;
using PrinterApp.Printing.Settings;
using PrinterApp.Raster;

namespace PrinterApp.Printing.Tests;

/// <summary>A new simulator for each test, asked for its capabilities as the app does.</summary>
public abstract class PrintingTest : IAsyncLifetime
{
    private readonly ConcurrentQueue<PrintProgress> _progress = [];

    protected Simulator Simulator { get; } = new(SimulatorPorts.Free, new() { PrintedPage = TimeSpan.FromMilliseconds(40), ReopenedPort = TimeSpan.FromSeconds(5) });

    protected static CancellationToken Cancel => TestContext.Current.CancellationToken;

    protected static PrintTiming Fast { get; } = new()
    {
        BetweenReadings = TimeSpan.FromMilliseconds(15),
        // Long enough for a slow machine that runs every test at once.
        LongestSilence = TimeSpan.FromSeconds(30),
        BriefStop = TimeSpan.Zero,
        AfterCancel = TimeSpan.FromSeconds(10),
    };

    protected IReadOnlyList<PrintProgress> Progress => [.. _progress];

    public async ValueTask InitializeAsync() => await Simulator.StartAsync();

    public ValueTask DisposeAsync()
    {
        Simulator.Dispose();
        GC.SuppressFinalize(this);
        return ValueTask.CompletedTask;
    }

    protected SimulatedDevice Device(string name) => Simulator.Devices.Single(d => d.Name == name);

    protected Task ChangeAsync(string device, string scenario) => Device(device).ChangeAsync(Scenario.Find(scenario)!);

    protected Uri Address(string device) => new UriBuilder(Device(device).Address) { Scheme = "ipp", Path = "ipp/print" }.Uri;

    protected IppClient Client(string device) => new(Address(device));

    protected async Task<CapabilitySet> CapabilitiesAsync(string device) =>
        new(await new IppCapabilitySource(Address(device)).ReadAsync(Cancel) ?? throw new InvalidOperationException());

    protected async Task<PrintRecipe> RecipeAsync(string device, PrintSettings settings) =>
        RecipeBuilder.Build(settings, await CapabilitiesAsync(device)) ?? throw new InvalidOperationException();

    internal static PrintSource Source(IOpenDocument document, PrintRecipe recipe) => new(
        document,
        LayoutPlanner.Plan(
            [.. Enumerable.Range(0, document.PageCount)],
            document.GetPageSize,
            new() { Sheet = recipe.Settings.Paper.Format, TwoSided = recipe.Settings.Sides != Sides.OneSided },
            Cancel),
        "Test");

    internal async Task<PrintOutcome> PrintAsync(string device, ColoredDocument document, PrintRecipe recipe, CancellationToken? cancel = null, PrintTiming? timing = null)
    {
        using var client = Client(device);
        return await new PrintSender(client, timing ?? Fast).PrintAsync(Source(document, recipe), recipe, new Listener(_progress), cancel ?? Cancel);
    }

    protected IReadOnlyList<ReceivedDocument> Received(string device) => Device(device).Printed!.Documents;

    internal static byte[] Drawn(ColoredDocument document, PrintRecipe recipe, int side)
    {
        var plan = Source(document, recipe).Plan;
        var format = recipe.Color.IsGray ? PixelFormat.Gray8 : PixelFormat.Rgb24;
        return SideRenderer.Draw(document, plan.Format, plan.Sides.ElementAt(side), recipe.Resolution, format, Cancel).Pixels.ToArray();
    }

    /// <summary>Not Progress of T: it would tell its news later and in any order.</summary>
    private sealed class Listener(ConcurrentQueue<PrintProgress> all) : IProgress<PrintProgress>
    {
        public void Report(PrintProgress value) => all.Enqueue(value);
    }
}
