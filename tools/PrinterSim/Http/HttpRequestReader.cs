using System.Globalization;
using System.Text;

namespace PrinterApp.PrinterSim.Http;

/// <summary>Reads the requests that follow one another on a connection.</summary>
internal sealed class HttpRequestReader(Stream stream)
{
    private const int MaximumLine = 16 * 1024, MaximumHeaders = 200, MaximumBody = 512 * 1024 * 1024;
    private static readonly TimeSpan Inactivity = TimeSpan.FromSeconds(30);

    private readonly byte[] _buffer = new byte[64 * 1024];
    private int _start, _end;

    /// <returns>The request and whether the client keeps the connection, or null when it has left.</returns>
    public async Task<(HttpRequest Request, bool KeepAlive)?> ReadAsync(CancellationToken cancel)
    {
        if (await ReadLineAsync(cancel) is not { } first) return null;
        if (first.Split(' ') is not [var method, var target, var protocol] || !protocol.StartsWith("HTTP/1.", StringComparison.Ordinal))
            throw new HttpFormatException("The request line is invalid.");
        var headers = await ReadHeadersAsync(cancel);
        var modern = protocol != "HTTP/1.0";
        if (modern && Has(headers, "Expect", "100-continue")) await stream.WriteAsync("HTTP/1.1 100 Continue\r\n\r\n"u8.ToArray(), cancel);
        var body = await ReadBodyAsync(headers, cancel);
        var keepAlive = modern ? !Has(headers, "Connection", "close") : Has(headers, "Connection", "keep-alive");
        return (new(method, target.Split('?')[0], headers, body), keepAlive);
    }

    private static bool Has(Dictionary<string, string> headers, string name, string word) =>
        headers.TryGetValue(name, out var value) && value.Contains(word, StringComparison.OrdinalIgnoreCase);

    private async Task<Dictionary<string, string>> ReadHeadersAsync(CancellationToken cancel)
    {
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        while (await RequiredLineAsync(cancel) is { Length: > 0 } line)
        {
            var colon = line.IndexOf(':', StringComparison.Ordinal);
            if (colon <= 0 || headers.Count == MaximumHeaders) throw new HttpFormatException("The headers are invalid.");
            headers[line[..colon]] = line[(colon + 1)..].Trim();
        }
        return headers;
    }

    private async Task<byte[]> ReadBodyAsync(Dictionary<string, string> headers, CancellationToken cancel)
    {
        if (Has(headers, "Transfer-Encoding", "chunked")) return await ReadChunksAsync(cancel);
        if (!headers.TryGetValue("Content-Length", out var text)) return [];
        if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var length) || length > MaximumBody)
            throw new HttpFormatException("The length is invalid.");
        var body = new byte[length];
        await FillAsync(body, cancel);
        return body;
    }

    private async Task<byte[]> ReadChunksAsync(CancellationToken cancel)
    {
        using var body = new MemoryStream();
        while (true)
        {
            var size = (await RequiredLineAsync(cancel)).Split(';')[0].Trim();
            if (!int.TryParse(size, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var length)
                || length < 0 || length > MaximumBody - body.Length)
                throw new HttpFormatException("The size of a chunk is invalid.");
            if (length == 0) break;
            var chunk = new byte[length];
            await FillAsync(chunk, cancel);
            body.Write(chunk);
            if (await RequiredLineAsync(cancel) != "") throw new HttpFormatException("A chunk is longer than announced.");
        }
        while (await RequiredLineAsync(cancel) != "") { } // trailers
        return body.ToArray();
    }

    private async Task FillAsync(Memory<byte> target, CancellationToken cancel)
    {
        while (target.Length > 0)
        {
            if (_start == _end && !await ReceiveAsync(cancel)) throw new HttpFormatException("The body is truncated.");
            var count = Math.Min(target.Length, _end - _start);
            _buffer.AsMemory(_start, count).CopyTo(target);
            _start += count;
            target = target[count..];
        }
    }

    private async Task<string> RequiredLineAsync(CancellationToken cancel) =>
        await ReadLineAsync(cancel) ?? throw new HttpFormatException("The request is truncated.");

    private async Task<string?> ReadLineAsync(CancellationToken cancel)
    {
        var line = new StringBuilder();
        while (true)
        {
            if (_start == _end && !await ReceiveAsync(cancel))
                return line.Length == 0 ? null : throw new HttpFormatException("The request is truncated.");
            var available = _buffer.AsSpan(_start, _end - _start);
            var feed = available.IndexOf((byte)'\n');
            var taken = feed < 0 ? available : available[..feed];
            line.Append(Encoding.Latin1.GetString(taken));
            _start += feed < 0 ? available.Length : feed + 1;
            if (line.Length > MaximumLine) throw new HttpFormatException("A line is too long.");
            if (feed >= 0) return line.ToString().TrimEnd('\r');
        }
    }

    private async Task<bool> ReceiveAsync(CancellationToken cancel)
    {
        using var patience = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        patience.CancelAfter(Inactivity);
        (_start, _end) = (0, await stream.ReadAsync(_buffer, patience.Token));
        return _end > 0;
    }
}
