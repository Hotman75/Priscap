using System.Security.Cryptography;
using System.Text;
using PrinterApp.App.Buying;
using PrinterApp.App.DevicePages;
using PrinterApp.App.Documents;
using PrinterApp.App.Phone;
using PrinterApp.App.Printers;
using PrinterApp.App.Printing;
using PrinterApp.App.Scanning;
using PrinterApp.App.Settings;
using PrinterApp.App.Troubleshooting;
using PrinterApp.App.Updates;
using PrinterApp.App.Upkeep;
using PrinterApp.App.Work;
using PrinterApp.Bridge.Content;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Devices.Queues;
using PrinterApp.Documents.Reading;
using PrinterApp.Storage.Files;
using PrinterApp.Storage.Journal;

namespace PrinterApp.App.Hosting;

/// <summary>Assembles the services and answers the interface. Knows nothing about Windows.</summary>
public sealed class AppHost : IDisposable
{
    /// <summary>A broken interface must not fill the disk.</summary>
    private const int LongestReport = 4000;

    private readonly ContentItem _icon;
    private readonly MakerSiteOpener _sites;
    private readonly IFilePicker _files;
    private readonly ISystemFolders _folders;
    private BridgeDispatcher? _bridge;

    public LocalJournal Journal { get; }

    public SettingsService Settings { get; }

    public PrintersService Printers { get; }

    public DocumentsService Documents { get; }

    public PrintService Printing { get; }

    public UpkeepService Upkeep { get; }

    public WorkService Work { get; }

    public ScanService Scanning { get; }

    public UpdateService Updates { get; }

    public PhoneService Phone { get; }

    public DevicePageService DevicePages { get; }

    public TroubleService Trouble { get; }

    public ProblemReport Report { get; }

    public ContentStore Content { get; } = new();

    public AppHost(DataFolder folder, LocalJournal journal, ContentItem icon, DeviceNetwork network, IPrintQueues queues, IFilePicker files, ISystemFolders folders, ISystemBrowser browser, ITextRecognizer recognizer, UpdateSetup updates, PhoneSetup phone, IDevicePageView devicePages)
    {
        (_icon, _files, _folders) = (icon, files, folders);
        Journal = journal;
        Settings = new SettingsService(folder, journal.Failure);
        Printers = new PrintersService(folder, Content, network, journal.Failure, note: journal.Information);
        Trouble = new TroubleService(Printers, network, queues, journal.Failure);
        Report = new ProblemReport(ProductInfo.Current.RepositoryUrl, browser, journal.Failure);
        _sites = new MakerSiteOpener(browser, journal.Failure);
        Documents = new DocumentsService(files, phone.Pictures, Path.Combine(WorkRoot(folder), "opened"), journal.Failure);
        Printing = new PrintService(Printers, Documents.Shelf, Content, journal.Failure);
        Upkeep = new UpkeepService(Printers, Printing, Documents.Shelf, folder, journal.Failure);
        Work = new WorkService(WorkRoot(folder), folder, Documents.Shelf, Content, folders, recognizer, () => ReadLanguage.Of(Settings.Current.Language), journal.Failure);
        Printing.Printed += Work.NotePrinted;
        Scanning = new ScanService(Printers, Work, folder, journal.Failure);
        Phone = new PhoneService(phone, Path.Combine(WorkRoot(folder), "phone"), Work, Content, journal.Failure);
        DevicePages = new DevicePageService(Printers, devicePages, new(folder, journal.Failure), journal.Failure);
        Updates = new UpdateService(updates, ProductInfo.Current, folder, Settings, TryHold, journal.Failure);
    }

    /// <summary>Starts answering the interface behind this transport.</summary>
    public void Connect(IBridgeTransport transport)
    {
        if (_bridge is not null) throw new InvalidOperationException("The interface is already connected.");
        var product = ProductInfo.Current;
        var info = new AppInfo(product.Name, product.Version, product.RepositoryUrl, Content.Publish(_icon));

        var bridge = new BridgeDispatcher(transport, Journal.Failure);
        bridge.Handle(BridgeContract.AppInfo, (_, _) => Task.FromResult(info));
        bridge.Handle(BridgeContract.ReadSettings, (_, _) => Task.FromResult(Settings.Current));
        bridge.Handle(BridgeContract.SaveSettings, (settings, _) => Task.FromResult(Settings.Save(settings)));
        bridge.Handle(BridgeContract.ReportFailure, (failure, _) =>
        {
            Journal.Failure(failure.Details[..Math.Min(failure.Details.Length, LongestReport)]);
            return Task.FromResult(new Nothing());
        });
        Settings.Changed += settings => bridge.Publish(BridgeContract.SettingsChanged, settings);
        PrinterCommands.Attach(bridge, Printers, _sites);
        DocumentCommands.Attach(bridge, Documents);
        PrintCommands.Attach(bridge, Printing);
        UpkeepCommands.Attach(bridge, Upkeep);
        ScanCommands.Attach(bridge, Scanning);
        PagesCommands.Attach(bridge, Work);
        TroubleCommands.Attach(bridge, Trouble, Report);
        UpdateCommands.Attach(bridge, Updates);
        PhoneCommands.Attach(bridge, Phone, Documents);
        DevicePageCommands.Attach(bridge, DevicePages);
        bridge.Start();
        _bridge = bridge;
        Journal.Information($"Started, version {product.Version}");
    }

    /// <summary>To call when the interface loads again: its previous commands are abandoned. A print or a scan goes on, and the scanned pages stay.</summary>
    public void InterfaceRestarted()
    {
        _bridge?.CancelAll();
        Phone.CloseAny();
        DevicePages.CloseAny();
        Documents.CloseAll();
    }

    /// <summary>Stops accepting work, all at once, so that nothing starts just before the app closes.</summary>
    /// <returns>To dispose for the work to be accepted again. Null while closing would lose something.</returns>
    private Holds? TryHold()
    {
        // First without holding anything: while a photocopy waits, the user must not be refused a print now and then.
        // A window that closes under a dialog of Windows may never end.
        if (_files.IsAsking || _folders.IsAsking || Work.IsBusy || Phone.IsBusy || DevicePages.IsOpen || Documents.HoldsReceived) return null;
        var held = new Holds();
        if (held.Add(Printing.TryHold()) && held.Add(Scanning.TryHold()) && held.Add(Work.TryHold())) return held;
        held.Dispose();
        return null;
    }

    public void Dispose()
    {
        _bridge?.Dispose();
        Updates.Dispose();
        Phone.Dispose();
        DevicePages.Dispose();
        // Before the pages it brings.
        Scanning.Dispose();
        Printing.Dispose();
        Work.Dispose();
        Documents.Dispose();
        Printers.Dispose();
    }

    /// <summary>
    /// Scanned pages are private: they do not go away with a drive that leaves this computer.
    /// On a borrowed computer, the temporary folder is also the one that gets cleaned.
    /// Each copy of the app has its own: one must not clean up what another is working on.
    /// </summary>
    private static string WorkRoot(DataFolder folder) =>
        folder.IsPortable ? Path.Combine(Path.GetTempPath(), $"{ProductInfo.Current.FileName}-work-{MarkOf(folder.Root)}") : folder.PathOf("work");

    private static string MarkOf(string path) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(path.ToUpperInvariant())))[..12];
}
