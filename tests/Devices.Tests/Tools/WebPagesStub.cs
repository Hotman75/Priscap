using System.Net;
using System.Net.Sockets;
using System.Text;

namespace PrinterApp.Devices.Tests.Tools;

/// <summary>A small web server, only heard on this machine, that answers each path as the test wants.</summary>
internal sealed class WebPagesStub : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly Func<string, (int Status, string Page)> _answer;
    private readonly string _type;

    public WebPagesStub(Func<string, (int Status, string Page)> answer, string type = "text/xml")
    {
        (_answer, _type) = (answer, type);
        _listener.Start();
        _ = ServeAsync();
    }

    public string Host { get; } = IPAddress.Loopback.ToString();
    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    public void Dispose() => _listener.Dispose();

    private async Task ServeAsync()
    {
        try
        {
            while (true)
            {
                using var client = await _listener.AcceptTcpClientAsync();
                await AnswerAsync(client.GetStream());
            }
        }
        catch (Exception ex) when (ex is SocketException or ObjectDisposedException or IOException)
        {
            // The test is over.
        }
    }

    private async Task AnswerAsync(NetworkStream stream)
    {
        using var reader = new StreamReader(stream, Encoding.Latin1, leaveOpen: true);
        var path = (await reader.ReadLineAsync())?.Split(' ') is [_, var asked, ..] ? asked : "";
        var length = 0;
        while (await reader.ReadLineAsync() is { Length: > 0 } line)
            if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)) length = int.Parse(line.AsSpan(15), System.Globalization.CultureInfo.InvariantCulture);
        // A connection closed on a body that was not read looks like a failure to the client.
        for (; length > 0; length--) if (reader.Read() < 0) break;
        var (status, page) = _answer(path);
        await stream.WriteAsync(Encoding.Latin1.GetBytes($"HTTP/1.1 {status} -\r\nContent-Type: {_type}\r\nContent-Length: {page.Length}\r\nConnection: close\r\n\r\n{page}"));
    }
}
