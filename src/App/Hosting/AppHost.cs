using System.Security.Cryptography;
using System.Text;
using PrinterApp.App.Documents;
using PrinterApp.App.Printers;
using PrinterApp.App.Printing;
using PrinterApp.App.Scanning;
using PrinterApp.App.Settings;
using PrinterApp.App.Work;
using PrinterApp.Bridge.Content;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Storage.Files;
using PrinterApp.Storage.Journal;

namespace PrinterApp.App.Hosting;

/// <summary>Assembles the services and answers the interface. Knows nothing about Windows.</summary>
public sealed class AppHost : IDisposable
{
    /// <summary>A broken interface must not fill the disk.</summary>
    private const int LongestReport = 4000;

    private readonly ContentItem _icon;
    private BridgeDispatcher? _bridge;

    public LocalJournal Journal { get; }

    public SettingsService Settings { get; }

    public PrintersService Printers { get; }

    public DocumentsService Documents { get; }

    public PrintService Printing { get; }

    public WorkService Work { get; }

    public ScanService Scanning { get; }

    public ContentStore Content { get; } = new();

    public AppHost(DataFolder folder, LocalJournal journal, ContentItem icon, DeviceNetwork network, IFilePicker files, ISystemFolders folders)
    {
        _icon = icon;
        Journal = journal;
        Settings = new SettingsService(folder, journal.Failure);
        Printers = new PrintersService(folder, Content, network, journal.Failure, note: journal.Information);
        Documents = new DocumentsService(files);
        Printing = new PrintService(Printers, Documents.Shelf, Content, journal.Failure);
        Work = new WorkService(WorkRoot(folder), folder, Documents.Shelf, Content, folders, journal.Failure);
        Scanning = new ScanService(Printers, Work, folder, journal.Failure);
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
        PrinterCommands.Attach(bridge, Printers);
        DocumentCommands.Attach(bridge, Documents);
        PrintCommands.Attach(bridge, Printing);
        ScanCommands.Attach(bridge, Scanning);
        PagesCommands.Attach(bridge, Work);
        bridge.Start();
        _bridge = bridge;
        Journal.Information($"Started, version {product.Version}");
    }

    /// <summary>To call when the interface loads again: its previous commands are abandoned. A print or a scan goes on, and the scanned pages stay.</summary>
    public void InterfaceRestarted()
    {
        _bridge?.CancelAll();
        Documents.CloseAll();
    }

    public void Dispose()
    {
        _bridge?.Dispose();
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
