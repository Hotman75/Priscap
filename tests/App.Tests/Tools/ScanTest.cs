using System.Collections.Concurrent;
using PrinterApp.App.Documents;
using PrinterApp.App.Printers;
using PrinterApp.App.Scanning;
using PrinterApp.App.Work;
using PrinterApp.Bridge.Content;
using PrinterApp.Bridge.Contract;
using PrinterApp.Discovery;
using PrinterApp.Discovery.Probing;
using PrinterApp.PrinterSim;
using PrinterApp.PrinterSim.Scenarios;
using PrinterApp.PrinterSim.Tests;
using PrinterApp.Storage.Files;
using PrinterApp.Tests;

namespace PrinterApp.App.Tests.Tools;

/// <summary>The services behind the "Scan" and "Photocopy" screens, with simulated scanners.</summary>
public abstract class ScanTest : SimulatorTest
{
    private readonly TemporaryFolder _folder = new();
    private readonly ConcurrentQueue<ScanRun?> _told = [];
    private readonly ConcurrentQueue<DeskState> _shown = [];
    private readonly ConcurrentQueue<Exception> _reported = [];

    protected ScanTest()
    {
        System = new(Directory.CreateDirectory(Path.Combine(_folder.Root, "documents")).FullName);
        var data = new DataFolder(Path.Combine(_folder.Root, "data"));
        Printers = new(data, Content, new DeviceNetwork(address => new AddressSource(address), () => [], () => []), _ => { });
        Documents = new(new NoPicker(), new PhoneTest.FakeConverter(), Path.Combine(_folder.Root, "opened"), _reported.Enqueue);
        Work = StartWork();
        Scanning = StartScanning();
        Scanning.Changed += activity => _told.Enqueue(activity.Runs is [.., var last] ? last : null);
        Work.Changed += _shown.Enqueue;
    }

    protected ContentStore Content { get; } = new();

    protected PrintersService Printers { get; }

    protected DocumentsService Documents { get; }

    protected WorkService Work { get; }

    protected ScanService Scanning { get; }

    internal FakeFolders System { get; }

    protected FakeTextRecognizer Recognizer { get; } = new();

    protected IReadOnlyList<ScanRun?> Told => [.. _told];

    protected IReadOnlyList<DeskState> Shown => [.. _shown];

    protected IReadOnlyList<Exception> Reported => [.. _reported];

    protected static ScanChoices Usual { get; } = new(null, ScanContentChoice.Document, ScanColorChoice.Color, 75, ScanSizeChoice.A4);

    protected override void Dispose(bool isDisposing)
    {
        Scanning.Dispose();
        Work.Dispose();
        Documents.Dispose();
        Printers.Dispose();
        _folder.Dispose();
        base.Dispose(isDisposing);
    }

    /// <summary>As the app does when it starts again.</summary>
    protected WorkService StartWork() =>
        new(Path.Combine(_folder.Root, "work"), new(Path.Combine(_folder.Root, "data")), Documents.Shelf, Content, System, Recognizer, () => "fr", _reported.Enqueue);

    protected ScanService StartScanning(TimeProvider? clock = null) =>
        new(Printers, Work, new(Path.Combine(_folder.Root, "data")), _reported.Enqueue, clock: clock);

    protected Task ChangeAsync(string device, string scenario) => Simulator.Devices.Single(d => d.Name == device).ChangeAsync(Scenario.Find(scenario)!);

    protected async Task<string> AddPrinterAsync(string device)
    {
        var address = Simulator.Devices.Single(d => d.Name == device).Address;
        return await Printers.AddAtAsync($"{address.Host}:{address.Port}", Cancel);
    }

    protected Task StartAsync(string printer, PageDesk desk = PageDesk.Scan, ScanSourceChoice? source = null) =>
        Scanning.StartAsync(new(desk, printer, Usual with { Source = source }, "Scan of today"), Cancel);

    protected ScanRun? RunOn(PageDesk desk = PageDesk.Scan) => Scanning.Current.Runs.SingleOrDefault(r => r.Desk == desk);

    protected async Task<ScanRun> EndAsync(PageDesk desk = PageDesk.Scan)
    {
        await UntilAsync(() => RunOn(desk) is { Stage: > ScanStage.Stopping });
        return RunOn(desk)!;
    }

    protected async Task<ScanRun> ScanAsync(string printer, PageDesk desk = PageDesk.Scan, ScanSourceChoice? source = null)
    {
        await StartAsync(printer, desk, source);
        return await EndAsync(desk);
    }

    internal WorkDocument DocumentOn(PageDesk desk = PageDesk.Scan) => Work.Of(desk).State.Document!;

    protected static async Task UntilAsync(Func<bool> isTrue)
    {
        using var patience = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        patience.CancelAfter(TimeSpan.FromSeconds(40));
        while (!isTrue()) await Task.Delay(20, patience.Token);
    }

    internal sealed class FakeFolders(string documents) : ISystemFolders
    {
        public string Documents { get; } = documents;

        public string? Next { get; set; }

        public bool IsAsking => false;

        public string? Shown { get; private set; }

        public Task<string?> PickAsync(string current, CancellationToken cancellationToken) => Task.FromResult(Next);

        public void Show(string file) => Shown = file;
    }

    private sealed class NoPicker : IFilePicker
    {
        public bool IsAsking => false;

        public Task<string?> PickAsync(CancellationToken cancellationToken) => Task.FromResult<string?>(null);
    }
}
