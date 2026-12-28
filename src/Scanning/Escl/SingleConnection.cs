using System.Net.Sockets;

namespace PrinterApp.Scanning.Escl;

/// <summary>
/// Lets a request connect only once. When a device closes the connection without an answer, .NET sends the request again
/// by itself: the scanner would give the page after the lost one, and nobody would know.
/// </summary>
/// <param name="outOfReach">How long the device may be out of reach before the connection is given up, even if nothing is expected yet.</param>
internal sealed class SingleConnection(TimeSpan outOfReach)
{
    private const int Checks = 3;

    private int _isUsed;

    public async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken cancellationToken)
    {
        if (Interlocked.Exchange(ref _isUsed, 1) == 1) throw new AlreadyAskedException();
        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            var pause = Math.Max(1, (int)(outOfReach.TotalSeconds / (Checks + 1)));
            socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);
            socket.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveTime, pause);
            socket.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveInterval, pause);
            socket.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveRetryCount, Checks);
            await socket.ConnectAsync(context.DnsEndPoint, cancellationToken);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    public sealed class AlreadyAskedException() : IOException("The device closed the connection without an answer.");
}
