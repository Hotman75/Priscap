using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using PrinterApp.Discovery.Mdns;

namespace PrinterApp.Discovery.Tests;

/// <summary>A device on the loopback that answers each question with packets made by the test, however wrong.</summary>
internal sealed class FakeResponder : IDisposable
{
    private readonly Socket _socket = new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
    private readonly Func<DnsQuestion, IEnumerable<byte[]>> _answer;
    private readonly Socket _sender;

    /// <param name="from">Where the answers come from; the address that was asked when null.</param>
    public FakeResponder(Func<DnsQuestion, IEnumerable<byte[]>> answer, IPAddress? from = null)
    {
        _answer = answer;
        _socket.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        _sender = _socket;
        if (from is not null)
        {
            _sender = new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            _sender.Bind(new IPEndPoint(from, 0));
        }
        _ = ServeAsync();
    }

    public ConcurrentQueue<DnsQuestion> Questions { get; } = new();

    public int Port => ((IPEndPoint)_socket.LocalEndPoint!).Port;

    public void Dispose()
    {
        _socket.Dispose();
        _sender.Dispose();
    }

    private async Task ServeAsync()
    {
        var buffer = new byte[DnsMessage.MaximumLength];
        while (true)
        {
            try
            {
                var received = await _socket.ReceiveFromAsync(buffer, new IPEndPoint(IPAddress.Any, 0));
                var question = DnsReader.Read(buffer.AsSpan(0, received.ReceivedBytes).ToArray()).Questions[0];
                Questions.Enqueue(question);
                foreach (var packet in _answer(question)) await _sender.SendToAsync(packet, received.RemoteEndPoint);
            }
            catch (SocketException ex) when (ex.SocketErrorCode == SocketError.ConnectionReset)
            {
                // Who asked has already left.
            }
            catch (Exception ex) when (ex is SocketException or ObjectDisposedException)
            {
                return;
            }
        }
    }
}
