using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;

namespace PrinterApp.PrinterSim.Http;

/// <summary>
/// An HTTP server on this machine only: the address is not a setting. It can be closed and opened
/// again on the same port, as when a printer is switched off and on.
/// </summary>
/// <param name="port">0 lets the system choose; the choice is then kept.</param>
/// <param name="certificate">Encrypts every connection; null for none. It stays with the caller.</param>
public sealed class LoopbackServer(int port, HttpHandler handler, X509Certificate2? certificate = null) : IDisposable
{
    private sealed record Session(TcpListener Listener, CancellationTokenSource Closed, ConcurrentDictionary<TcpClient, bool> Clients);

    private readonly Lock _gate = new();
    private Session? _session;

    public int Port { get; private set; } = port;

    public bool IsListening => _session is not null;

    public Uri BaseAddress => new($"{(certificate is null ? "http" : "https")}://{IPAddress.Loopback}:{Port}/");

    public void Start()
    {
        lock (_gate)
        {
            if (_session is not null) return;
            // Without exclusive use, two programs could share a port on Windows without any error.
            var listener = new TcpListener(IPAddress.Loopback, Port) { ExclusiveAddressUse = true };
            try
            {
                listener.Start();
            }
            catch
            {
                listener.Dispose();
                throw;
            }
            Port = ((IPEndPoint)listener.LocalEndpoint).Port;
            _session = new(listener, new(), new());
            _ = AcceptAsync(_session);
        }
    }

    /// <summary>Opens the port again; the system may hold it for a moment after it was closed.</summary>
    public async Task RestartAsync(TimeSpan patience)
    {
        var elapsed = Stopwatch.StartNew();
        while (true)
        {
            try
            {
                Start();
                return;
            }
            catch (SocketException) when (elapsed.Elapsed < patience)
            {
                await Task.Delay(50);
            }
        }
    }

    /// <summary>Closes the port and cuts every connection.</summary>
    public void Stop()
    {
        lock (_gate)
        {
            if (_session is not { } session) return;
            _session = null;
            session.Closed.Cancel();
            session.Listener.Dispose();
            foreach (var client in session.Clients.Keys) Cut(client);
        }
    }

    public void Dispose() => Stop();

    private async Task AcceptAsync(Session session)
    {
        while (true)
        {
            TcpClient client;
            try
            {
                client = await session.Listener.AcceptTcpClientAsync(session.Closed.Token);
            }
            catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException)
            {
                return;
            }
            catch (SocketException) when (!session.Closed.IsCancellationRequested)
            {
                continue; // this client left before it was served
            }
            catch (SocketException)
            {
                return;
            }
            session.Clients[client] = true;
            if (session.Closed.IsCancellationRequested) Cut(client);
            else _ = ServeAsync(session, client);
        }
    }

    private async Task ServeAsync(Session session, TcpClient client)
    {
        try
        {
            await Task.Yield();
            client.NoDelay = true;
            if (certificate is null)
            {
                await HttpConnection.ServeAsync(client.GetStream(), handler, session.Closed.Token);
                return;
            }
            await using var encrypted = new SslStream(client.GetStream());
            await encrypted.AuthenticateAsServerAsync(new SslServerAuthenticationOptions { ServerCertificate = certificate }, session.Closed.Token);
            await HttpConnection.ServeAsync(encrypted, handler, session.Closed.Token);
        }
        catch (Exception ex) when (ex is IOException or AuthenticationException or OperationCanceledException or ObjectDisposedException or InvalidOperationException)
        {
            // The client left, stayed silent too long, or the port was closed.
        }
        finally
        {
            session.Clients.TryRemove(client, out _);
            client.Dispose();
        }
    }

    /// <summary>An immediate cut: a normal closing would hold the port for minutes.</summary>
    private static void Cut(TcpClient client)
    {
        try
        {
            client.LingerState = new(true, 0);
        }
        catch (Exception ex) when (ex is SocketException or ObjectDisposedException or NullReferenceException)
        {
            // Already closed.
        }
        client.Dispose();
    }
}
