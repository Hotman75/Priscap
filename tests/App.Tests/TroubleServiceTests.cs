using PrinterApp.App.Printers;
using PrinterApp.App.Troubleshooting;
using PrinterApp.Bridge.Content;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Devices.Queues;
using PrinterApp.Discovery;
using PrinterApp.Discovery.Probing;
using PrinterApp.PrinterSim.Scenarios;
using PrinterApp.PrinterSim.Tests;
using PrinterApp.Storage.Files;
using PrinterApp.Tests;

namespace PrinterApp.App.Tests;

/// <summary>Each failure gives the right cause and the right repair, on queues that only exist here.</summary>
public sealed class TroubleServiceTests : SimulatorTest
{
    private const string Gone = "192.0.2.7";

    private readonly TemporaryFolder _folder = new();
    private readonly FakeQueues _system = new();
    private readonly List<Exception> _reported = [];
    private readonly PrintersService _printers;
    private readonly TroubleService _trouble;
    private bool _isConnected = true;
    private IDiscoverySource _there = new Nobody(DiscoveryError.NoAnswer);

    public TroubleServiceTests()
    {
        var network = new DeviceNetwork(Probe, () => [], () => []) { IsConnected = () => _isConnected };
        _printers = new PrintersService(new DataFolder(_folder.Root), new ContentStore(), network, _ => { });
        _trouble = new TroubleService(_printers, network, _system, _reported.Add) { SecondLook = TimeSpan.FromMilliseconds(1), LongLook = TimeSpan.FromMilliseconds(1) };
    }

    protected override void Dispose(bool isDisposing)
    {
        _printers.Dispose();
        _folder.Dispose();
        base.Dispose(isDisposing);
    }

    [Fact]
    public async Task Without_a_network_nothing_else_matters()
    {
        var id = await AddAsync();
        Assert.Equal(TroubleOutcome.Fine, (await CheckAsync(id, TroubleStep.Network)).Outcome);
        _isConnected = false;
        Assert.Equal(TroubleCause.NoNetwork, (await CheckAsync(id, TroubleStep.Network)).Cause);
    }

    [Fact]
    public async Task A_printer_that_is_off_is_told_and_one_that_is_back_too()
    {
        var id = await AddAsync();
        Assert.Equal(new TroubleFinding(TroubleOutcome.Fine), await CheckAsync(id, TroubleStep.Printer));
        await Hp.ChangeAsync(Scenario.Offline);
        Assert.Equal(TroubleCause.NoAnswer, (await CheckAsync(id, TroubleStep.Printer)).Cause);
        await Hp.ChangeAsync(Scenario.Normal);
        Assert.Equal(TroubleOutcome.Fine, (await CheckAsync(id, TroubleStep.Printer)).Outcome);
    }

    [Fact]
    public async Task What_stops_the_printer_is_told_and_low_ink_is_not_a_stop()
    {
        var id = await AddAsync();
        await CheckAsync(id, TroubleStep.Printer);
        Assert.Equal(TroubleOutcome.Fine, (await CheckAsync(id, TroubleStep.Message)).Outcome);
        await Hp.ChangeAsync(Scenario.Jam);
        await CheckAsync(id, TroubleStep.Printer);
        Assert.Equal(TroubleCause.PrinterMessage, (await CheckAsync(id, TroubleStep.Message)).Cause);
    }

    [Fact]
    public async Task A_damaged_document_is_named_and_only_it_is_deleted()
    {
        var id = await AddAsync();
        _system.Add(Queue(Doc(4, "Water bill.pdf", QueuedDocumentState.Failed), Doc(5, "Letter"), Doc(6, "Ticket")));

        var finding = await CheckAsync(id, TroubleStep.Queue);
        Assert.Equal(new(TroubleOutcome.Cause, null, TroubleCause.DocumentBlocked, "Office", new(4, "Water bill.pdf", 0)), finding with { Others = null });
        Assert.Equal(2, finding.Others?.Count);
        var repair = Repair(id, finding);
        Assert.Equal(TroubleRepairOutcome.Done, (await _trouble.RepairAsync(repair, Cancel)).Outcome);
        Assert.Equal([5, 6], _system.Queues.Single().Documents.Select(d => d.Number));
        _system.Change(q => q with { Documents = [Doc(5, "Letter", QueuedDocumentState.Printing), Doc(6, "Ticket")] });
        finding = await CheckAsync(id, TroubleStep.Queue);
        Assert.Equal((TroubleOutcome.Fine, "Ticket"), (finding.Outcome, finding.Others?.Single()));
        Assert.Equal(TroubleRepairOutcome.Changed, (await _trouble.UndoAsync(repair, Cancel)).Outcome);
    }

    [Fact]
    public async Task A_document_that_took_the_number_of_another_is_not_deleted()
    {
        var id = await AddAsync();
        _system.Add(Queue(Doc(4, "Water bill.pdf", QueuedDocumentState.Failed)));
        var repair = Repair(id, await CheckAsync(id, TroubleStep.Queue));

        _system.Change(q => q with { Documents = [Doc(4, "Thesis", QueuedDocumentState.Failed)] });
        Assert.Equal(TroubleRepairOutcome.Changed, (await _trouble.RepairAsync(repair, Cancel)).Outcome);
        _system.Change(q => q with { Documents = [Doc(4, "Water bill.pdf", QueuedDocumentState.Failed) with { Sent = 9 }] });
        Assert.Equal(TroubleRepairOutcome.Changed, (await _trouble.RepairAsync(repair, Cancel)).Outcome);
        _system.Change(q => q with { Documents = [Doc(4, "Water bill.pdf", QueuedDocumentState.Printing)] });
        Assert.Equal(TroubleRepairOutcome.Changed, (await _trouble.RepairAsync(repair, Cancel)).Outcome);
        Assert.Empty(_system.Done);
    }

    [Theory]
    [InlineData(QueuedDocumentState.Failed)]
    [InlineData(QueuedDocumentState.Retrying)]
    public async Task A_document_that_fails_only_for_a_moment_is_left_alone(QueuedDocumentState failing)
    {
        var id = await AddAsync();
        _system.Add(Queue(Doc(4, "Letter", failing)));
        _system.OnRead = count =>
        {
            if (count == 2) _system.Change(q => q with { Documents = [Doc(4, "Letter", QueuedDocumentState.Printing)] });
        };
        Assert.Equal(TroubleOutcome.Fine, (await CheckAsync(id, TroubleStep.Queue)).Outcome);
    }

    [Fact]
    public async Task A_document_that_fails_at_each_try_is_told()
    {
        var id = await AddAsync();
        _system.Add(Queue(Doc(4, "Letter", QueuedDocumentState.Retrying)));
        _system.OnRead = count =>
        {
            if (count == 2) _system.Change(q => q with { Documents = [Doc(4, "Letter", QueuedDocumentState.Failed)] });
        };
        Assert.Equal(TroubleCause.DocumentBlocked, (await CheckAsync(id, TroubleStep.Queue)).Cause);
    }

    [Fact]
    public async Task A_document_that_does_not_finish_leaving_is_told()
    {
        var id = await AddAsync();
        _system.Add(Queue(Doc(4, "Letter", QueuedDocumentState.Deleting), Doc(5, "Ticket")));
        var finding = await CheckAsync(id, TroubleStep.Queue);
        Assert.Equal((TroubleCause.DeletionStuck, 1), (finding.Cause, finding.Others?.Count));
        Assert.Equal(TroubleRepairOutcome.Changed, (await _trouble.RepairAsync(Repair(id, finding), Cancel)).Outcome);
    }

    [Theory]
    [InlineData(TroubleCause.QueuePaused, TroubleStep.Queue)]
    [InlineData(TroubleCause.MarkedOffline, TroubleStep.Windows)]
    public async Task A_queue_that_waits_for_nothing_starts_again_and_that_can_be_undone(TroubleCause cause, TroubleStep step)
    {
        var id = await AddAsync();
        var held = Queue() with { IsPaused = cause == TroubleCause.QueuePaused, IsMarkedOffline = cause == TroubleCause.MarkedOffline };
        _system.Add(held);

        var finding = await CheckAsync(id, step);
        Assert.Equal((cause, "Office"), (finding.Cause, finding.Queue));
        var repair = Repair(id, finding);
        Assert.Equal(TroubleRepairOutcome.Changed, (await _trouble.UndoAsync(repair, Cancel)).Outcome);
        Assert.Equal(TroubleRepairOutcome.Done, (await _trouble.RepairAsync(repair, Cancel)).Outcome);
        Assert.Equal(TroubleOutcome.Fine, (await CheckAsync(id, step)).Outcome);
        Assert.Equal(TroubleRepairOutcome.Changed, (await _trouble.RepairAsync(repair, Cancel)).Outcome);

        Assert.Equal(TroubleRepairOutcome.Done, (await _trouble.UndoAsync(repair, Cancel)).Outcome);
        Assert.Equal((held.IsPaused, held.IsMarkedOffline), (_system.Queues.Single().IsPaused, _system.Queues.Single().IsMarkedOffline));
        Assert.Equal(TroubleRepairOutcome.Changed, (await _trouble.UndoAsync(repair, Cancel)).Outcome);
    }

    [Fact]
    public async Task Documents_held_by_the_offline_mark_are_told_before_the_one_that_failed()
    {
        var id = await AddAsync();
        _system.Add(Queue(Doc(4, "Letter", QueuedDocumentState.Failed)) with { IsMarkedOffline = true });
        var finding = await CheckAsync(id, TroubleStep.Queue);
        // Nobody knows whether that one will print once the mark is gone.
        Assert.Equal((TroubleCause.MarkedOffline, 0), (finding.Cause, finding.Others?.Count));
    }

    [Fact]
    public async Task An_old_address_is_told_and_its_documents_are_never_deleted()
    {
        var id = await AddAsync();
        var queue = Queue(Doc(4, "Letter", QueuedDocumentState.Failed)) with { Driver = await ModelAsync(id) + " series", Hosts = [Gone] };
        _system.Add(queue);
        foreach (var step in new[] { TroubleStep.Queue, TroubleStep.Windows })
            Assert.Equal(TroubleCause.OldAddress, (await CheckAsync(id, step)).Cause);
        var repair = new TroubleRepair(id, TroubleCause.DocumentBlocked, "Office", new(4, "Letter", 0));
        Assert.Equal(TroubleRepairOutcome.Changed, (await _trouble.RepairAsync(repair, Cancel)).Outcome);

        // Another printer of the same model lives there, or something that does not tell what it is.
        foreach (var other in new IDiscoverySource[] { new Neighbor(new AddressSource(new("127.0.0.1", Hp.Port))), new Nobody(DiscoveryError.NotAPrinter), new Nobody(DiscoveryError.CertificateRefused) })
        {
            _there = other;
            Assert.Equal(TroubleNote.NotInSystem, (await CheckAsync(id, TroubleStep.Queue)).Note);
        }
        Assert.Empty(_system.Done);
    }

    [Fact]
    public async Task A_name_that_leads_to_the_printer_is_not_an_old_address()
    {
        var id = await AddAsync();
        _system.Add(Queue() with { Driver = await ModelAsync(id), Hosts = [Gone], IsPaused = true });
        _there = new AddressSource(new("127.0.0.1", Hp.Port));
        Assert.Equal(TroubleCause.QueuePaused, (await CheckAsync(id, TroubleStep.Queue)).Cause);
    }

    [Fact]
    public async Task Without_an_address_only_the_one_queue_of_the_model_is_taken()
    {
        var id = await AddAsync();
        var model = await ModelAsync(id);
        _system.Add(Queue() with { Name = "Near", Driver = model + "0", Hosts = [], IsPaused = true });
        Assert.Equal(TroubleNote.NotInSystem, (await CheckAsync(id, TroubleStep.Queue)).Note);
        _system.Add(Queue() with { Name = "One", Driver = model + " series", Hosts = [], IsPaused = true });
        Assert.Equal("One", (await CheckAsync(id, TroubleStep.Queue)).Queue);
        _system.Add(Queue() with { Name = "Two", Driver = model, Hosts = [], IsPaused = true });
        Assert.Equal(TroubleNote.NotInSystem, (await CheckAsync(id, TroubleStep.Queue)).Note);
    }

    [Fact]
    public async Task A_queue_known_by_its_model_only_is_left_alone_when_a_twin_is_near()
    {
        var id = await AddAsync();
        var model = await ModelAsync(id);
        _system.Add(Queue() with { Name = "Server", Driver = model, Hosts = [], IsElsewhere = true, IsPaused = true });
        Assert.Equal(TroubleNote.NotInSystem, (await CheckAsync(id, TroubleStep.Queue)).Note);

        _system.Add(Queue() with { Name = "Twin", Driver = model, Hosts = [Gone] });
        _system.Add(Queue() with { Name = "One", Driver = model, Hosts = [], IsPaused = true });
        _there = new Neighbor(new AddressSource(new("127.0.0.1", Hp.Port)));
        Assert.Equal(TroubleNote.NotInSystem, (await CheckAsync(id, TroubleStep.Queue)).Note);
        foreach (var name in new[] { "Server", "One" })
            Assert.Equal(TroubleRepairOutcome.Changed, (await _trouble.RepairAsync(new(id, TroubleCause.QueuePaused, name), Cancel)).Outcome);
        Assert.Empty(_system.Done);
    }

    [Fact]
    public async Task A_document_that_fails_just_after_the_queue_started_is_told()
    {
        var id = await AddAsync();
        _system.Add(Queue(Doc(4, "Letter")));
        _system.OnRead = count =>
        {
            if (count == 2) _system.Change(q => q with { Documents = [Doc(4, "Letter", QueuedDocumentState.Failed)] });
        };
        Assert.Equal(TroubleCause.DocumentBlocked, (await CheckAsync(id, TroubleStep.Queue)).Cause);
    }

    [Theory]
    [InlineData(QueuedDocumentState.Paused, TroubleCause.DocumentPaused)]
    [InlineData(QueuedDocumentState.Held, TroubleCause.DocumentHeld)]
    public async Task A_document_that_is_held_is_told_and_never_touched(QueuedDocumentState held, TroubleCause cause)
    {
        var id = await AddAsync();
        _system.Add(Queue(Doc(3, "Old", QueuedDocumentState.Printed), Doc(4, "Letter", held), Doc(5, "Ticket")));
        var finding = await CheckAsync(id, TroubleStep.Queue);
        Assert.Equal((cause, "Letter", 1), (finding.Cause, finding.Document?.Name, finding.Others?.Count));
        Assert.Equal(TroubleRepairOutcome.Changed, (await _trouble.RepairAsync(Repair(id, finding), Cancel)).Outcome);
        Assert.Empty(_system.Done);
    }

    [Theory]
    [InlineData(TroubleCause.DocumentBlocked)]
    [InlineData(TroubleCause.MarkedOffline)]
    public async Task A_document_that_is_held_does_not_hide_what_stops_the_others(TroubleCause worse)
    {
        var id = await AddAsync();
        _system.Add(Queue(Doc(4, "Letter", QueuedDocumentState.Paused)) with { Name = "First" });
        _system.Add(worse == TroubleCause.MarkedOffline ? Queue() with { IsMarkedOffline = true } : Queue(Doc(7, "Ticket", QueuedDocumentState.Failed)));
        var finding = await CheckAsync(id, TroubleStep.Queue);
        Assert.Equal((worse, "Office"), (finding.Cause, finding.Queue));
    }

    [Fact]
    public async Task A_document_that_waits_while_nothing_prints_is_not_said_to_be_fine()
    {
        var id = await AddAsync();
        _system.Add(Queue(Doc(4, "Letter")));
        Assert.Equal(new(TroubleOutcome.Skipped, TroubleNote.StillWaiting), await CheckAsync(id, TroubleStep.Queue));
        _system.OnRead = count =>
        {
            if (count == 6) _system.Change(q => q with { Documents = [Doc(4, "Letter", QueuedDocumentState.Printing)] });
        };
        Assert.Equal(TroubleOutcome.Fine, (await CheckAsync(id, TroubleStep.Queue)).Outcome);
    }

    [Fact]
    public async Task Another_queue_that_cannot_be_read_hides_nothing()
    {
        var id = await AddAsync();
        _system.Add(Queue() with { Name = "Unreadable", Hosts = ["192.0.2.9"] });
        _system.Add(Queue() with { IsPaused = true });
        _system.Unreadable = "Unreadable";
        Assert.Equal(TroubleCause.QueuePaused, (await CheckAsync(id, TroubleStep.Queue)).Cause);
        _system.Unreadable = "Office";
        Assert.Equal(TroubleNote.Unread, (await CheckAsync(id, TroubleStep.Queue)).Note);
    }

    [Fact]
    public async Task The_queue_of_another_printer_is_never_touched()
    {
        var id = await AddAsync();
        _system.Add(Queue(Doc(4, "Letter", QueuedDocumentState.Failed)) with { IsPaused = true, Hosts = ["192.0.2.9"] });
        Assert.Equal(new(TroubleOutcome.Skipped, TroubleNote.NotInSystem), await CheckAsync(id, TroubleStep.Queue));
        Assert.Equal(TroubleRepairOutcome.Changed, (await _trouble.RepairAsync(new(id, TroubleCause.QueuePaused, "Office"), Cancel)).Outcome);
        Assert.Empty(_system.Done);
    }

    [Fact]
    public async Task What_the_system_refuses_or_does_not_tell_is_said()
    {
        var id = await AddAsync();
        _system.Add(Queue() with { IsPaused = true });
        var repair = Repair(id, await CheckAsync(id, TroubleStep.Queue));
        _system.OnChange = new PrintQueueException(PrintQueueProblem.Refused);
        Assert.Equal(TroubleRepairOutcome.Refused, (await _trouble.RepairAsync(repair, Cancel)).Outcome);
        Assert.Equal(TroubleRepairOutcome.Changed, (await _trouble.UndoAsync(repair, Cancel)).Outcome);
        _system.OnChange = new PrintQueueException(PrintQueueProblem.Late);
        Assert.Equal(TroubleRepairOutcome.Late, (await _trouble.RepairAsync(repair, Cancel)).Outcome);
        _system.OnChange = new PrintQueueException(PrintQueueProblem.Other);
        Assert.Equal(TroubleRepairOutcome.Failed, (await _trouble.RepairAsync(repair, Cancel)).Outcome);

        _system.OnRead = _ => throw new PrintQueueException(PrintQueueProblem.ServiceStopped);
        Assert.Equal(TroubleCause.ServiceStopped, (await CheckAsync(id, TroubleStep.Queue)).Cause);
        _system.OnRead = _ => throw new PrintQueueException(PrintQueueProblem.Other);
        Assert.Equal(new(TroubleOutcome.Skipped, TroubleNote.Unread), await CheckAsync(id, TroubleStep.Windows));
        Assert.Equal(4, _reported.Count);
    }

    [Fact]
    public async Task A_printer_that_was_removed_is_an_error() =>
        Assert.Equal(BridgeErrorCodes.PrinterGone, (await Assert.ThrowsAsync<BridgeException>(() => CheckAsync(Guid.NewGuid().ToString(), TroubleStep.Queue))).Code);

    private PrinterSim.SimulatedDevice Hp => Simulator.Devices.Single(d => d.Name == "hp");

    private IDiscoverySource Probe(DeviceAddress address) =>
        address.Host != Gone ? new AddressSource(address) : _there;

    private Task<string> AddAsync() => _printers.AddAtAsync($"127.0.0.1:{Hp.Port}", Cancel);

    private async Task<string> ModelAsync(string id)
    {
        while (_printers.Current.Printers.Single(p => p.Id == id).Model is not { Length: > 0 }) await Task.Delay(20, Cancel);
        return _printers.Current.Printers.Single(p => p.Id == id).Model!;
    }

    private Task<TroubleFinding> CheckAsync(string id, TroubleStep step) => _trouble.CheckAsync(new(id, step), Cancel);

    private static TroubleRepair Repair(string id, TroubleFinding finding) => new(id, finding.Cause!.Value, finding.Queue!, finding.Document);

    private static SystemPrinter Queue(params QueuedDocument[] documents) => new("Office", "Generic driver", ["127.0.0.1"], false, false, documents);

    private static QueuedDocument Doc(int number, string name, QueuedDocumentState state = QueuedDocumentState.Waiting) => new(number, name, state);

    private sealed class Nobody(DiscoveryError why) : IDiscoverySource
    {
        public IAsyncEnumerable<Sighting> FindAsync(CancellationToken cancellationToken) => throw new DiscoveryException(why);
    }

    /// <summary>The same model at another address.</summary>
    private sealed class Neighbor(IDiscoverySource twin) : IDiscoverySource
    {
        public IAsyncEnumerable<Sighting> FindAsync(CancellationToken cancellationToken) =>
            twin.FindAsync(cancellationToken).Select(sighting => sighting with { Addresses = [System.Net.IPAddress.Parse(Gone)] });
    }

    private sealed class FakeQueues : IPrintQueues
    {
        private int _reads;

        public List<SystemPrinter> Queues { get; private set; } = [];

        public List<string> Done { get; } = [];

        public Action<int> OnRead { get; set; } = _ => { };

        public PrintQueueException? OnChange { get; set; }

        public string? Unreadable { get; set; }

        public void Add(SystemPrinter queue) => Queues.Add(queue);

        public void Change(Func<SystemPrinter, SystemPrinter> change) => Queues = [.. Queues.Select(change)];

        public IReadOnlyList<SystemPrinter> Read()
        {
            OnRead(++_reads);
            return [.. Queues.Select(q => q with { Documents = [] })];
        }

        public IReadOnlyList<QueuedDocument> ReadDocuments(string queue) =>
            queue == Unreadable ? throw new PrintQueueException(PrintQueueProblem.Other) : Queues.Single(q => q.Name == queue).Documents;

        public void SetPaused(string queue, bool isPaused) => Do(queue, $"pause {isPaused}", q => q with { IsPaused = isPaused });

        public void SetMarkedOffline(string queue, bool isOffline) => Do(queue, $"offline {isOffline}", q => q with { IsMarkedOffline = isOffline });

        public void Delete(string queue, int document) =>
            Do(queue, $"delete {document}", q => q with { Documents = [.. q.Documents.Where(d => d.Number != document)] });

        private void Do(string queue, string what, Func<SystemPrinter, SystemPrinter> change)
        {
            if (OnChange is not null) throw OnChange;
            Done.Add(what);
            Change(q => q.Name == queue ? change(q) : q);
        }
    }
}
