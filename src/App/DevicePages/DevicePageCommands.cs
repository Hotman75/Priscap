using PrinterApp.App.Hosting;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;

namespace PrinterApp.App.DevicePages;

/// <summary>Links the commands of the interface to the page of a printer.</summary>
internal static class DevicePageCommands
{
    public static void Attach(BridgeDispatcher bridge, DevicePageService pages)
    {
        bridge.Handle(BridgeContract.OpenDevicePage, (asked, _) => Task.FromResult(pages.Open(asked.Visit, asked.PrinterId)));
        bridge.Handle(BridgeContract.PlaceDevicePage, (place, _) => Answer.Done(() => pages.Place(place)));
        bridge.Handle(BridgeContract.TrustDevicePage, (asked, _) => Answer.Done(() => pages.Trust(asked.Visit, asked.Certificate)));
        bridge.Handle(BridgeContract.CloseDevicePage, (visit, _) => Answer.Done(() => pages.Close(visit.Visit)));
        pages.Changed += state => bridge.Publish(BridgeContract.DevicePageChanged, state);
    }
}
