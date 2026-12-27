using System.Collections.Concurrent;

namespace PrinterApp.Bridge.Content;

public sealed record ContentItem(string MediaType, Func<Stream> Open);

/// <summary>
/// Images and files the interface may read, by address. The interface never sees a path,
/// and can only reach what the core has published here.
/// </summary>
public sealed class ContentStore
{
    public const string Prefix = "/content/";

    private readonly ConcurrentDictionary<string, ContentItem> _items = new();

    /// <returns>The address to give to the interface.</returns>
    public string Publish(ContentItem item)
    {
        var address = Prefix + Guid.NewGuid().ToString("N");
        _items[address] = item;
        return address;
    }

    public void Withdraw(string address) => _items.TryRemove(address, out _);

    public ContentItem? Find(string address) => _items.GetValueOrDefault(address);
}
