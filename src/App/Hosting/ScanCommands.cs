using PrinterApp.App.Scanning;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;

namespace PrinterApp.App.Hosting;

internal static class ScanCommands
{
    public static void Attach(BridgeDispatcher bridge, ScanService scanning)
    {
        bridge.Handle(BridgeContract.ReadScanOffer, (printer, cancel) => scanning.OfferAsync(printer.Id, cancel));
        bridge.Handle(BridgeContract.ReadFeeder, (printer, cancel) => scanning.FeederAsync(printer.Id, cancel));
        bridge.Handle(BridgeContract.StartScan, async (order, cancel) =>
        {
            await scanning.StartAsync(order, cancel);
            return new Nothing();
        });
        bridge.Handle(BridgeContract.ReadScan, (_, _) => Task.FromResult(scanning.Current));
        bridge.Handle(BridgeContract.StopScan, (_, _) => Answer.Done(scanning.Stop));
        bridge.Handle(BridgeContract.DismissScan, (order, _) => Answer.Done(() => scanning.Dismiss(order.Desk)));
        scanning.Changed += activity => bridge.Publish(BridgeContract.ScanChanged, activity);
    }
}
