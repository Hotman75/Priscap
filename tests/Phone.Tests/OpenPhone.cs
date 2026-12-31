using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;

namespace PrinterApp.Phone.Tests;

/// <summary>A server that only this computer can reach: Windows asks for no right there.</summary>
internal sealed class OpenPhone : IDisposable
{
    public FakeDesk Desk { get; } = new();

    public PhoneServer Server { get; }

    public int Port { get; } = FreePort();

    public ConcurrentQueue<Exception> Reported { get; } = [];

    public HttpClient Client { get; } = new();

    public OpenPhone(PhoneLimits? limits = null, Func<IPAddress, IPAddress, bool>? isNear = null) =>
        Server = PhoneServer.Open(new("localhost", Port, "/test/"), Desk, limits ?? new(), isNear ?? ((_, _) => true), Reported.Enqueue)
            ?? throw new InvalidOperationException("The port was taken.");

    public Uri At(string path) => new($"http://localhost:{Port}{Server.Path}{path}");

    public Task<HttpResponseMessage> GetAsync(string path) => Client.GetAsync(At(path), TestContext.Current.CancellationToken);

    public Task<HttpResponseMessage> SendAsync(string? name, HttpContent content)
    {
        var request = new HttpRequestMessage(HttpMethod.Put, At("files")) { Content = content };
        content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        if (name is not null) request.Headers.Add("X-File-Name", Uri.EscapeDataString(name));
        return Client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    public static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    public void Dispose()
    {
        Client.Dispose();
        Server.Dispose();
    }
}
