using System.Text;

namespace PrinterApp.Phone.Tests;

internal sealed class FakeDesk : IPhoneDesk
{
    public List<(string Name, byte[] Content)> Received { get; } = [];

    public int ScanPages { get; set; } = 2;

    public PhoneReceipt Receipt { get; set; } = PhoneReceipt.Kept;

    /// <summary>Called instead of keeping the file.</summary>
    public Func<Stream, CancellationToken, Task>? OnReceive { get; set; }

    public PhoneWelcome Welcome => new("Some app", "Desk <1>", ScanPages);

    public PhoneFile? FindPart(string path) => path is "index.html" or "page.js" ? Text(path, "text/html; charset=utf-8", null) : null;

    public async Task<PhoneReceipt> ReceiveAsync(string name, Stream content, CancellationToken cancellationToken)
    {
        if (OnReceive is { } receive)
        {
            await receive(content, cancellationToken);
            return Receipt;
        }
        using var kept = new MemoryStream();
        await content.CopyToAsync(kept, cancellationToken);
        lock (Received) Received.Add((name, kept.ToArray()));
        return Receipt;
    }

    public Task<PhoneFile?> TakeScanAsync(CancellationToken cancellationToken) =>
        Task.FromResult(ScanPages == 0 ? null : Text("all", "application/pdf", "Été 1.pdf"));

    public Task<PhoneFile?> TakePictureAsync(int page, CancellationToken cancellationToken) =>
        Task.FromResult(page < 1 || page > ScanPages ? null : Text($"page {page}", "image/jpeg", $"Scan {page}.jpg"));

    private static PhoneFile Text(string text, string type, string? name) => new(new MemoryStream(Encoding.UTF8.GetBytes(text)), type, name);
}
