using System.Collections.Concurrent;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using PrinterApp.Ipp.Client;
using PrinterApp.Ipp.Wire;

namespace PrinterApp.Ipp.Tests;

/// <param name="Head">Request line and headers.</param>
internal sealed record ReceivedRequest(string Head, byte[] Body)
{
    public IppMessage Message => IppReader.Read(Body);
}

/// <summary>
/// A web server of a few lines, on the loopback, that answers each request with the bytes it is given.
/// With a certificate it speaks TLS, and also plain HTTP on the same port if asked to.
/// </summary>
internal sealed class FakePrinter : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly Func<ReceivedRequest, byte[]> _answer;
    private readonly X509Certificate2? _certificate;
    private readonly bool _isAlsoPlain;

    public FakePrinter(Func<ReceivedRequest, byte[]> answer, X509Certificate2? certificate = null, bool isAlsoPlain = false)
    {
        (_answer, _certificate, _isAlsoPlain) = (answer, certificate, isAlsoPlain);
        _listener.Start();
        _ = AcceptAsync();
    }

    public ConcurrentQueue<ReceivedRequest> Requests { get; } = new();

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    public Uri Uri => new($"{(_certificate is null ? "ipp" : "ipps")}://127.0.0.1:{Port}/ipp/print");

    public IppClient Client(IppClientOptions? options = null) => new(Uri, options);

    /// <summary>Answers with this status, the number of the request and these groups.</summary>
    public static Func<ReceivedRequest, byte[]> Ipp(IppStatus status, params IppGroup[] groups) => request =>
        Ok(IppWriter.Write(new(new(2, 0), (ushort)status, request.Message.RequestId, groups)));

    public static byte[] Ok(byte[] body) => Http("200 OK", body);

    public static byte[] Http(string status, byte[] body, string headers = "") =>
        [.. Encoding.ASCII.GetBytes($"HTTP/1.1 {status}\r\nContent-Length: {body.Length}\r\n{headers}\r\n"), .. body];

    public void Dispose() => _listener.Dispose();

    private async Task AcceptAsync()
    {
        try
        {
            while (true) _ = ServeAsync(await _listener.AcceptTcpClientAsync());
        }
        catch (Exception ex) when (ex is SocketException or ObjectDisposedException) { }
    }

    private static async Task<bool> StartsWithTlsAsync(Socket socket)
    {
        const byte Handshake = 0x16;
        var first = new byte[1];
        return await socket.ReceiveAsync(first, SocketFlags.Peek) == 1 && first[0] == Handshake;
    }

    private async Task ServeAsync(TcpClient client)
    {
        using (client)
        {
            try
            {
                Stream stream = client.GetStream();
                if (_certificate is not null && (!_isAlsoPlain || await StartsWithTlsAsync(client.Client)))
                {
                    var secure = new SslStream(stream);
                    await secure.AuthenticateAsServerAsync(_certificate);
                    stream = secure;
                }
                while (await HttpRequestReader.ReadAsync(stream) is { } request)
                {
                    Requests.Enqueue(request);
                    await stream.WriteAsync(_answer(request));
                }
            }
            catch (Exception ex) when (ex is IOException or System.Security.Authentication.AuthenticationException) { }
        }
    }
}
