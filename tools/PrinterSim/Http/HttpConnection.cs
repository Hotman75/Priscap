using System.Net;
using System.Net.Sockets;
using System.Text;

namespace PrinterApp.PrinterSim.Http;

public delegate Task<HttpResponse> HttpHandler(HttpRequest request, CancellationToken cancel);

/// <summary>Serves one client until it leaves.</summary>
internal static class HttpConnection
{
    public static async Task ServeAsync(TcpClient client, HttpHandler handler, CancellationToken cancel)
    {
        client.NoDelay = true;
        var stream = client.GetStream();
        var reader = new HttpRequestReader(stream);
        try
        {
            while (await reader.ReadAsync(cancel) is var (request, keepAlive))
            {
                var response = await AnswerAsync(request, handler, cancel);
                await WriteAsync(stream, response, keepAlive, withBody: request.Method != "HEAD", cancel);
                if (!keepAlive) return;
            }
        }
        catch (HttpFormatException ex)
        {
            await WriteAsync(stream, HttpResponse.Text(400, ex.Message), keepAlive: false, withBody: true, cancel);
        }
    }

    private static async Task<HttpResponse> AnswerAsync(HttpRequest request, HttpHandler handler, CancellationToken cancel)
    {
        try
        {
            return await handler(request, cancel);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // A fault of the simulator: said in the answer, so that the test that meets it shows it.
            return HttpResponse.Text(500, ex.ToString());
        }
    }

    private static async Task WriteAsync(Stream stream, HttpResponse response, bool keepAlive, bool withBody, CancellationToken cancel)
    {
        var head = new StringBuilder()
            .Append("HTTP/1.1 ").Append(response.Status).Append(' ').Append((HttpStatusCode)response.Status).Append("\r\n")
            .Append("Server: PrinterSim\r\nContent-Type: ").Append(response.ContentType)
            .Append("\r\nContent-Length: ").Append(response.Body.Length).Append("\r\n");
        foreach (var (name, value) in response.Headers) head.Append(name).Append(": ").Append(value).Append("\r\n");
        if (!keepAlive) head.Append("Connection: close\r\n");
        await stream.WriteAsync(Encoding.Latin1.GetBytes(head.Append("\r\n").ToString()), cancel);
        if (withBody) await stream.WriteAsync(response.Body, cancel);
    }
}
