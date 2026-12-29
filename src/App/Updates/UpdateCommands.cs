using PrinterApp.App.Hosting;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;

namespace PrinterApp.App.Updates;

/// <summary>Links the commands of the interface to the updates.</summary>
internal static class UpdateCommands
{
    public static void Attach(BridgeDispatcher bridge, UpdateService updates)
    {
        bridge.Handle(BridgeContract.ReadUpdates, (_, _) =>
        {
            // The first question of an interface that shows.
            updates.NoteStarted();
            return Task.FromResult(updates.Current);
        });
        bridge.Handle(BridgeContract.CheckUpdates, (_, _) => Answer.Done(updates.Check));
        bridge.Handle(BridgeContract.PostponeUpdate, (_, _) => Answer.Done(updates.Postpone));
        bridge.Handle(BridgeContract.InstallUpdate, (_, _) => Answer.Done(updates.Install));
        bridge.Handle(BridgeContract.CancelUpdate, (_, _) => Answer.Done(updates.Cancel));
        bridge.Handle(BridgeContract.DismissUpdateResult, (_, _) => Answer.Done(updates.Dismiss));
        updates.Changed += state => bridge.Publish(BridgeContract.UpdatesChanged, state);
    }
}
