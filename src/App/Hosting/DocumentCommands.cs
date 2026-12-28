using PrinterApp.App.Documents;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;

namespace PrinterApp.App.Hosting;

internal static class DocumentCommands
{
    public static void Attach(BridgeDispatcher bridge, DocumentsService documents)
    {
        bridge.Handle(BridgeContract.ChooseDocument, (_, cancel) => documents.ChooseAsync(cancel));
        bridge.Handle(BridgeContract.OpenDropped, (dropped, cancel) => documents.OpenDroppedAsync(dropped.Token, cancel));
        bridge.Handle(BridgeContract.UnlockDocument, (given, cancel) => documents.UnlockAsync(given.LockedId, given.Password, cancel));
        bridge.Handle(BridgeContract.JoinDocuments, (group, cancel) => Task.FromResult(documents.Join(group.Ids, cancel)));
        bridge.Handle(BridgeContract.CloseDocument, (document, _) =>
        {
            documents.Close(document.Id);
            return Task.FromResult(new Nothing());
        });
    }
}
