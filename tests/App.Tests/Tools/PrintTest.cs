using System.Collections.Concurrent;
using PrinterApp.App.Documents;
using PrinterApp.App.Printers;
using PrinterApp.App.Printing;
using PrinterApp.Bridge.Content;
using PrinterApp.Bridge.Contract;
using PrinterApp.Discovery;
using PrinterApp.Discovery.Probing;
using PrinterApp.Documents.Tests.Making;
using PrinterApp.PrinterSim;
using PrinterApp.PrinterSim.Scenarios;
using PrinterApp.PrinterSim.Tests;
using PrinterApp.Printing.Jobs;
using PrinterApp.Storage.Files;
using PrinterApp.Tests;

namespace PrinterApp.App.Tests.Tools;

/// <summary>The services behind the "Print" screen, with simulated printers and files made for the test.</summary>
public abstract class PrintTest : SimulatorTest
{
    private readonly TemporaryFolder _folder = new();
    private readonly ConcurrentQueue<PrintRun?> _told = [];
    private readonly ConcurrentQueue<Exception> _reported = [];

    protected PrintTest()
    {
        Printers = new(new DataFolder(DataPath), Content, new DeviceNetwork(address => new AddressSource(address), () => [], () => []), _ => { });
        Documents = new(Picker, Converter, CopiesPath, _reported.Enqueue);
        Printing = new(Printers, Documents.Shelf, Content, _reported.Enqueue, new PrintTiming
        {
            BetweenReadings = TimeSpan.FromMilliseconds(15),
            // A busy machine must not take a late answer for a lost printer.
            LongestSilence = TimeSpan.FromSeconds(30),
            BriefStop = TimeSpan.Zero,
            AfterCancel = TimeSpan.FromSeconds(30),
        });
        Printing.Changed += activity => _told.Enqueue(activity.Run);
    }

    /// <summary>Where the services keep what they remember.</summary>
    protected string DataPath => Path.Combine(_folder.Root, "data");

    protected ContentStore Content { get; } = new();

    protected PrintersService Printers { get; }

    protected DocumentsService Documents { get; }

    protected PrintService Printing { get; }

    internal ScriptedPicker Picker { get; } = new();

    internal PhoneTest.FakeConverter Converter { get; } = new();

    /// <summary>Where the pictures that only the system can read are written again.</summary>
    protected string CopiesPath => Path.Combine(_folder.Root, "opened");

    /// <summary>What the interface was told, in order.</summary>
    protected IReadOnlyList<PrintRun?> Told => [.. _told];

    protected IReadOnlyList<Exception> Reported => [.. _reported];

    protected override void Dispose(bool isDisposing)
    {
        Printing.Dispose();
        Documents.Dispose();
        Printers.Dispose();
        _folder.Dispose();
        base.Dispose(isDisposing);
    }

    protected SimulatedDevice Device(string name) => Simulator.Devices.Single(d => d.Name == name);

    protected Task ChangeAsync(string device, string scenario) => Device(device).ChangeAsync(Scenario.Find(scenario)!);

    protected async Task<string> AddPrinterAsync(string device)
    {
        var address = Device(device).Address;
        return await Printers.AddAtAsync($"{address.Host}:{address.Port}", Cancel);
    }

    protected string Save(string name, byte[] content)
    {
        var path = Path.Combine(_folder.Root, name);
        File.WriteAllBytes(path, content);
        return path;
    }

    protected async Task<OpenedDocument> OpenAsync(string name, byte[] content)
    {
        Picker.Next = Save(name, content);
        var choice = await Documents.ChooseAsync(Cancel);
        Assert.Equal(DocumentChoiceStatus.Opened, choice.Status);
        return choice.Document!;
    }

    /// <summary>Four pages of different sizes, one of them lying.</summary>
    protected Task<OpenedDocument> OpenPagesAsync() => OpenAsync("Pages.pdf", PageDocuments.MixedSizes());

    protected async Task<PrintRequest> RequestAsync(string documentId, string printerId, Func<PrintChoices, PrintChoices>? change = null)
    {
        // The country of this computer must not decide of the result.
        var usual = (await Printing.OfferAsync(printerId, Cancel)).Defaults with { Paper = "iso_a4_210x297mm" };
        return new(documentId, printerId, change?.Invoke(usual) ?? usual);
    }

    protected async Task<PrintRun> EndAsync()
    {
        await UntilAsync(() => Printing.Current.Run is { Stage: > PrintStage.Canceling });
        return Printing.Current.Run!;
    }

    protected static async Task UntilAsync(Func<bool> isTrue)
    {
        using var patience = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        patience.CancelAfter(TimeSpan.FromSeconds(120));
        while (!isTrue()) await Task.Delay(20, patience.Token);
    }

    internal sealed class ScriptedPicker : IFilePicker
    {
        public string? Next { get; set; }

        public bool IsAsking => false;

        public Task<string?> PickAsync(CancellationToken cancellationToken) => Task.FromResult(Next);
    }
}
