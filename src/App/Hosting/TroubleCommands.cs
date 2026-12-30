using PrinterApp.App.Troubleshooting;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;

namespace PrinterApp.App.Hosting;

/// <summary>Links what the interface asks when nothing prints to the service that looks for the cause.</summary>
internal static class TroubleCommands
{
    public static void Attach(BridgeDispatcher bridge, TroubleService trouble, ProblemReport report)
    {
        bridge.Handle(BridgeContract.CheckTrouble, trouble.CheckAsync);
        bridge.Handle(BridgeContract.RepairTrouble, trouble.RepairAsync);
        bridge.Handle(BridgeContract.UndoRepair, trouble.UndoAsync);
        bridge.Handle(BridgeContract.ReportTrouble, report.OpenAsync);
    }
}
