using PrinterApp.App.Upkeep;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;

namespace PrinterApp.App.Hosting;

internal static class UpkeepCommands
{
    public static void Attach(BridgeDispatcher bridge, UpkeepService upkeep)
    {
        bridge.Handle(BridgeContract.ReadUpkeep, (printer, _) => Task.FromResult(upkeep.Read(printer.Id)));
        bridge.Handle(BridgeContract.BeginCleaning, (printer, cancel) => upkeep.BeginCleaningAsync(printer.Id, cancel));
        bridge.Handle(BridgeContract.EndCleaning, (printer, cancel) => upkeep.EndCleaningAsync(printer.Id, cancel));
        bridge.Handle(BridgeContract.AbandonCleaning, (printer, _) => Task.FromResult(upkeep.AbandonCleaning(printer.Id)));
        bridge.Handle(BridgeContract.RemindOfUpkeep, (reminder, _) => Task.FromResult(upkeep.Remind(reminder)));
        bridge.Handle(BridgeContract.PrintTestPage, upkeep.PrintTestPageAsync);
    }
}
