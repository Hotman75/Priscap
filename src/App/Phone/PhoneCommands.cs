using PrinterApp.App.Documents;
using PrinterApp.App.Hosting;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;

namespace PrinterApp.App.Phone;

/// <summary>Links the commands of the interface to the exchange with a phone.</summary>
internal static class PhoneCommands
{
    public static void Attach(BridgeDispatcher bridge, PhoneService phone, DocumentsService documents)
    {
        bridge.Handle(BridgeContract.OpenPhone, (visit, _) => Task.FromResult(phone.Open(visit.Id)));
        bridge.Handle(BridgeContract.ClosePhone, (visit, _) => Answer.Done(() => phone.Close(visit.Id)));
        bridge.Handle(BridgeContract.RemoveReceived, (file, _) => Answer.Done(() => phone.Remove(file.Id)));
        bridge.Handle(BridgeContract.TakeReceived, (asked, _) =>
        {
            var taken = phone.Take(Math.Max(asked.Most, 0));
            return Task.FromResult(new TakenFiles([.. taken.Select(path => new TakenFile(Path.GetFileName(path), documents.Offer(path)))], phone.State.Files.Count));
        });
        bridge.Handle(BridgeContract.OpenNetworkSettings, (_, _) => Answer.Done(phone.OpenNetworkSettings));
        phone.Changed += state => bridge.Publish(BridgeContract.PhoneChanged, state);
    }
}
