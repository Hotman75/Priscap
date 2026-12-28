using PrinterApp.App.Printing;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;

namespace PrinterApp.App.Hosting;

internal static class PrintCommands
{
    public static void Attach(BridgeDispatcher bridge, PrintService printing)
    {
        bridge.Handle(BridgeContract.ReadPrintOffer, (printer, cancel) => printing.OfferAsync(printer.Id, cancel));
        bridge.Handle(BridgeContract.PreviewPrint, printing.PreviewAsync);
        bridge.Handle(BridgeContract.StartPrint, printing.StartAsync);
        bridge.Handle(BridgeContract.ReadPrint, (_, _) => Task.FromResult(printing.Current));
        bridge.Handle(BridgeContract.CancelPrint, (_, _) => Done(printing.Cancel));
        bridge.Handle(BridgeContract.DismissPrint, (_, _) => Done(printing.Dismiss));
        printing.Changed += activity => bridge.Publish(BridgeContract.PrintChanged, activity);
    }

    private static Task<Nothing> Done(Action work)
    {
        work();
        return Task.FromResult(new Nothing());
    }
}
