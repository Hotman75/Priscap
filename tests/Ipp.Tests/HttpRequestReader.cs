using System.Globalization;
using System.Text;

namespace PrinterApp.Ipp.Tests;

/// <summary>Reads one HTTP request, whether its length is announced or it comes in chunks.</summary>
internal static class HttpRequestReader
{
    public static async Task<ReceivedRequest?> ReadAsync(Stream stream)
    {
        var head = new StringBuilder();
        while (await LineAsync(stream) is { } line)
        {
            if (line.Length > 0)
            {
                head.Append(line).Append('\n');
                continue;
            }
            var text = head.ToString();
            if (text.Contains("Expect: 100-continue", StringComparison.OrdinalIgnoreCase))
                await stream.WriteAsync("HTTP/1.1 100 Continue\r\n\r\n"u8.ToArray());
            return new(text, await BodyAsync(stream, text));
        }
        return null;
    }

    private static async Task<byte[]> BodyAsync(Stream stream, string head)
    {
        const string Length = "Content-Length: ";
        if (head.Split('\n').FirstOrDefault(l => l.StartsWith(Length, StringComparison.OrdinalIgnoreCase)) is { } header)
            return await ExactlyAsync(stream, int.Parse(header[Length.Length..], CultureInfo.InvariantCulture));
        if (!head.Contains("Transfer-Encoding: chunked", StringComparison.OrdinalIgnoreCase)) return [];
        List<byte> body = [];
        while (true)
        {
            var size = int.Parse((await LineAsync(stream))!, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            body.AddRange(await ExactlyAsync(stream, size));
            await LineAsync(stream);
            if (size == 0) return [.. body];
        }
    }

    private static async Task<byte[]> ExactlyAsync(Stream stream, int length)
    {
        var bytes = new byte[length];
        await stream.ReadExactlyAsync(bytes);
        return bytes;
    }

    private static async Task<string?> LineAsync(Stream stream)
    {
        var line = new StringBuilder();
        var one = new byte[1];
        while (await stream.ReadAsync(one) == 1)
        {
            if (one[0] == '\n') return line.ToString().TrimEnd('\r');
            line.Append((char)one[0]);
        }
        return null;
    }
}
