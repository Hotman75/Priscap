namespace PrinterApp.Ipp.Client;

public static class BoundedContent
{
    /// <summary>Reads what a device sends, and gives up as soon as it is longer than allowed.</summary>
    /// <returns>The bytes, or null when there are too many.</returns>
    public static async Task<ReadOnlyMemory<byte>?> ReadAsync(HttpContent content, int maximum, CancellationToken cancellationToken)
    {
        if (content.Headers.ContentLength > maximum) return null;
        await using var body = await content.ReadAsStreamAsync(cancellationToken);
        using var received = new MemoryStream();
        var buffer = new byte[16 * 1024];
        while (await body.ReadAsync(buffer, cancellationToken) is var read and > 0)
        {
            if (received.Length + read > maximum) return null;
            received.Write(buffer, 0, read);
        }
        return received.GetBuffer().AsMemory(0, (int)received.Length);
    }
}
