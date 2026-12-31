using PrinterApp.Phone;

namespace PrinterApp.App.Phone;

/// <summary>All that a phone can reach.</summary>
internal sealed class PhoneDesk(PhoneSetup setup, PhoneInbox inbox, PhoneScans scans) : IPhoneDesk
{
    public PhoneWelcome Welcome => new(ProductInfo.Current.Name, Environment.MachineName, scans.Pages);

    public PhoneFile? FindPart(string path) => setup.FindPart(path);

    public Task<PhoneReceipt> ReceiveAsync(string name, Stream content, CancellationToken cancellationToken) => inbox.ReceiveAsync(name, content, cancellationToken);

    public Task<PhoneFile?> TakeScanAsync(CancellationToken cancellationToken) => Task.Run(() => scans.WritePdf(cancellationToken), cancellationToken);

    public Task<PhoneFile?> TakePictureAsync(int page, CancellationToken cancellationToken) => Task.Run(() => scans.WritePicture(page, cancellationToken), cancellationToken);
}
