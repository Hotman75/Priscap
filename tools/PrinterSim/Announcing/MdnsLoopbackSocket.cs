using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace PrinterApp.PrinterSim.Announcing;

/// <summary>
/// Listens to questions asked on this machine, and only there: the socket is bound to the loopback
/// address, joins the group on the loopback interface alone and refuses any other destination.
/// A simulated printer must never appear on a real network.
/// </summary>
internal sealed class MdnsLoopbackSocket : IDisposable
{
    public static IPEndPoint GroupV4 { get; } = new(IPAddress.Parse("224.0.0.251"), 5353);

    public static IPEndPoint GroupV6 { get; } = new(IPAddress.Parse("ff02::fb"), 5353);

    private readonly byte[] _buffer = new byte[9000];

    /// <param name="group">Decides between IPv4 and IPv6.</param>
    public MdnsLoopbackSocket(IPEndPoint group)
    {
        Socket = new Socket(group.AddressFamily, SocketType.Dgram, ProtocolType.Udp);
        try
        {
            // The system listens on the same port.
            Socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            if (group.AddressFamily == AddressFamily.InterNetwork)
            {
                Socket.Bind(new IPEndPoint(IPAddress.Loopback, group.Port));
                Socket.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastInterface, IPAddress.Loopback.GetAddressBytes());
                Socket.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.AddMembership, new MulticastOption(group.Address, IPAddress.Loopback));
            }
            else
            {
                var loopback = NetworkInterface.IPv6LoopbackInterfaceIndex;
                Socket.Bind(new IPEndPoint(IPAddress.IPv6Loopback, group.Port));
                Socket.SetSocketOption(SocketOptionLevel.IPv6, SocketOptionName.MulticastInterface, loopback);
                Socket.SetSocketOption(SocketOptionLevel.IPv6, SocketOptionName.AddMembership, new IPv6MulticastOption(group.Address, loopback));
            }
        }
        catch
        {
            Socket.Dispose();
            throw;
        }
    }

    internal Socket Socket { get; }

    /// <returns>The packet and its sender, or null if it did not come from this machine.</returns>
    public async Task<(ReadOnlyMemory<byte> Packet, IPEndPoint Sender)?> ReceiveAsync(CancellationToken cancellationToken)
    {
        try
        {
            var any = new IPEndPoint(Socket.AddressFamily == AddressFamily.InterNetwork ? IPAddress.Any : IPAddress.IPv6Any, 0);
            var received = await Socket.ReceiveFromAsync(_buffer, SocketFlags.None, any, cancellationToken);
            var sender = (IPEndPoint)received.RemoteEndPoint;
            return IPAddress.IsLoopback(sender.Address) ? (_buffer.AsSpan(0, received.ReceivedBytes).ToArray(), sender) : null;
        }
        catch (SocketException ex) when (ex.SocketErrorCode is SocketError.ConnectionReset or SocketError.MessageSize)
        {
            return null; // the program that asked has already left, or sent nonsense
        }
    }

    public async Task SendAsync(byte[] packet, IPEndPoint destination, CancellationToken cancellationToken)
    {
        if (!IPAddress.IsLoopback(destination.Address)) throw new InvalidOperationException("A simulated printer only answers this machine.");
        await Socket.SendToAsync(packet, SocketFlags.None, destination, cancellationToken);
    }

    public void Dispose() => Socket.Dispose();
}
