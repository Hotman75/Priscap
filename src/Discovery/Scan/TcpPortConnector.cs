using System.Net;
using System.Net.Sockets;

namespace PrinterApp.Discovery.Scan;

public sealed class TcpPortConnector(TimeSpan? timeout = null) : IPortConnector
{
    private readonly TimeSpan _timeout = timeout ?? TimeSpan.FromSeconds(1);

    public async Task<bool> IsOpenAsync(IPEndPoint endpoint, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(_timeout);
        using var socket = new Socket(endpoint.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
        try
        {
            await socket.ConnectAsync(endpoint, limit.Token);
            return true;
        }
        catch (Exception ex) when (ex is SocketException or OperationCanceledException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return false;
        }
    }
}
