using PrinterApp.App.Printers;
using PrinterApp.App.Settings;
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

    public ContentStore Content { get; } = new();

    public AppHost(DataFolder folder, LocalJournal journal, ContentItem icon, DeviceNetwork network)
    {
        _icon = icon;
        Journal = journal;
        Settings = new SettingsService(folder, journal.Failure);
        Printers = new PrintersService(folder, Content, network, journal.Failure);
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
        bridge.Start();
        _bridge = bridge;
        Journal.Information($"Started, version {product.Version}");
    }

    /// <summary>To call when the interface loads again: its previous commands are abandoned.</summary>
    public void InterfaceRestarted() => _bridge?.CancelAll();

    public void Dispose()
    {
        _bridge?.Dispose();
        Printers.Dispose();
    }
}
