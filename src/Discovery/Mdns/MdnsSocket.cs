using System.Net;
using System.Net.Sockets;

namespace PrinterApp.Discovery.Mdns;

/// <summary>
/// Asks a whole network, or one device. Asks from a port of its own rather than from 5353: devices then answer to this port alone,
/// and nothing has to be shared with the mDNS service of the system.
/// </summary>
internal sealed class MdnsSocket : IDisposable
{
    private readonly Socket _socket;
    private readonly IPEndPoint _destination;
    private readonly Func<IPAddress, bool> _isExpected;
    private readonly byte[] _buffer = new byte[DnsMessage.MaximumLength];

    private MdnsSocket(IPEndPoint destination, IPAddress local, Func<IPAddress, bool> isExpected, Action<Socket>? prepare = null)
    {
        (_destination, _isExpected) = (destination, isExpected);
        _socket = new Socket(destination.AddressFamily, SocketType.Dgram, ProtocolType.Udp);
        try
        {
            prepare?.Invoke(_socket);
            _socket.Bind(new IPEndPoint(local, 0));
        }
        catch
        {
            _socket.Dispose();
            throw;
        }
    }

    /// <summary>Asks every device of a network, and listens to the neighbours only.</summary>
    public static MdnsSocket OnLink(MdnsLink link)
    {
        var isV4 = link.Address.AddressFamily == AddressFamily.InterNetwork;
        var group = isV4
            ? MdnsOptions.GroupV4
            : new(new IPAddress(MdnsOptions.GroupV6.Address.GetAddressBytes(), link.InterfaceIndex), MdnsOptions.GroupV6.Port);
        return new(group, link.Address, link.Reaches, socket =>
        {
            if (isV4) socket.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastInterface, link.Address.GetAddressBytes());
            else socket.SetSocketOption(SocketOptionLevel.IPv6, SocketOptionName.MulticastInterface, link.InterfaceIndex);
            socket.SetSocketOption(isV4 ? SocketOptionLevel.IP : SocketOptionLevel.IPv6, SocketOptionName.MulticastTimeToLive, 255);
        });
    }

    /// <summary>Asks one device, and listens to nothing else.</summary>
    public static MdnsSocket To(IPEndPoint device) => new(
        device,
        device.AddressFamily == AddressFamily.InterNetwork ? IPAddress.Any : IPAddress.IPv6Any,
        sender => sender.GetAddressBytes().AsSpan().SequenceEqual(device.Address.GetAddressBytes()));

    /// <summary>One question per packet: some devices only read the first one.</summary>
    public async Task AskAsync(DnsQuestion question, CancellationToken cancellationToken)
    {
        var packet = DnsWriter.Write(new(0, IsResponse: false, [question], []));
        await _socket.SendToAsync(packet, SocketFlags.None, _destination, cancellationToken);
    }

    /// <returns>The next valid answer from whom it was expected, or null if this packet was something else.</returns>
    public async Task<DnsMessage?> ReceiveAsync(CancellationToken cancellationToken)
    {
        try
        {
            var from = new IPEndPoint(_socket.AddressFamily == AddressFamily.InterNetwork ? IPAddress.Any : IPAddress.IPv6Any, 0);
            var received = await _socket.ReceiveFromAsync(_buffer, SocketFlags.None, from, cancellationToken);
            if (!_isExpected(((IPEndPoint)received.RemoteEndPoint).Address)) return null;
            var message = DnsReader.Read(_buffer.AsSpan(0, received.ReceivedBytes).ToArray());
            return message.IsResponse ? message : null;
        }
        catch (DnsFormatException)
        {
            return null;
        }
        catch (SocketException ex) when (ex.SocketErrorCode is SocketError.ConnectionReset or SocketError.NetworkReset or SocketError.MessageSize)
        {
            return null; // about one packet, not about the socket
        }
    }

    public void Dispose() => _socket.Dispose();
}
