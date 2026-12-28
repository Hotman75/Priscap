namespace PrinterApp.Scanning.Escl;

internal static class PageContent
{
    private const int Longest = 512 * 1024 * 1024;

    /// <summary>Reads a page, however long it takes, as long as it keeps coming.</summary>
    /// <param name="patience">How long nothing may come before the page is given up.</param>
    /// <exception cref="ScanException">The page is lost: the scanner would not give it again.</exception>
    public static async Task<ScannedPage> ReceiveAsync(HttpResponseMessage response, int number, TimeSpan patience, CancellationToken cancellationToken)
    {
        using var stalled = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        ReadOnlyMemory<byte>? received;
        try
        {
            received = await ReadAsync(response.Content, patience, stalled);
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException or HttpRequestException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw new ScanException(ScanError.ContactLost, ex);
        }
        if (received is not { } data || ScanFormats.Recognize(data.Span) is not { } format) throw new ScanException(ScanError.UnreadablePage);
        // Without a length, a connection that is cut looks like the end of the page.
        var isBounded = response.Content.Headers.ContentLength is not null || response.Headers.TransferEncodingChunked == true;
        return isBounded || format.HasEnd(data.Span) ? new(number, format, data) : throw new ScanException(ScanError.ContactLost);
    }

    /// <returns>Null when the page is too long.</returns>
    private static async Task<ReadOnlyMemory<byte>?> ReadAsync(HttpContent content, TimeSpan patience, CancellationTokenSource stalled)
    {
        if (content.Headers.ContentLength > Longest) return null;
        stalled.CancelAfter(patience);
        await using var body = await content.ReadAsStreamAsync(stalled.Token);
        // Grows with what comes: the announced length is not to be trusted.
        using var received = new MemoryStream();
        var buffer = new byte[64 * 1024];
        while (await body.ReadAsync(buffer, stalled.Token) is var read and > 0)
        {
            stalled.CancelAfter(patience);
            if (received.Length + read > Longest) return null;
            received.Write(buffer, 0, read);
        }
        return received.GetBuffer().AsMemory(0, (int)received.Length);
    }
}
