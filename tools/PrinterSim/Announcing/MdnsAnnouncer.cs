using System.Net;
using System.Net.Sockets;

namespace PrinterApp.PrinterSim.Announcing;

/// <summary>
/// Makes simulated services discoverable from this machine. Only answers questions, directly to the
/// program that asked: it never announces anything by itself.
/// </summary>
public sealed class MdnsAnnouncer : IAsyncDisposable
{
    private readonly CancellationTokenSource _stop = new();
    private readonly List<MdnsLoopbackSocket> _sockets = [];
    private readonly bool _isTerse;
    private readonly Task _running;
    private volatile MdnsZone _zone;

    /// <param name="isTerse">Answers strictly what is asked, as some printers do.</param>
    public MdnsAnnouncer(IReadOnlyList<AnnouncedService> services, bool isTerse = false)
        : this(services, isTerse, Socket.OSSupportsIPv6 ? [MdnsLoopbackSocket.GroupV4, MdnsLoopbackSocket.GroupV6] : [MdnsLoopbackSocket.GroupV4])
    {
    }

    internal MdnsAnnouncer(IReadOnlyList<AnnouncedService> services, bool isTerse, IReadOnlyList<IPEndPoint> groups)
    {
        _isTerse = isTerse;
        _zone = new MdnsZone(services, isTerse);
        try
        {
            foreach (var group in groups) _sockets.Add(new MdnsLoopbackSocket(group));
        }
        catch
        {
            _sockets.ForEach(s => s.Dispose());
            throw;
        }
        _running = Task.WhenAll(_sockets.Select(ServeAsync));
    }

    internal IReadOnlyList<MdnsLoopbackSocket> Sockets => _sockets;

    /// <summary>Answers with these services from now on.</summary>
    public void Replace(IReadOnlyList<AnnouncedService> services) => _zone = new MdnsZone(services, _isTerse);

    public async ValueTask DisposeAsync()
    {
        try
        {
            await _stop.CancelAsync();
            await _running;
        }
        finally
        {
            _sockets.ForEach(s => s.Dispose());
            _stop.Dispose();
        }
    }

    /// <summary>An answer that cannot leave is lost, like any packet: the next questions still get theirs.</summary>
    private async Task SendAsync(MdnsLoopbackSocket socket, byte[] answer, IPEndPoint destination)
    {
        try
        {
            await socket.SendAsync(answer, destination, _stop.Token);
        }
        catch (SocketException)
        {
            // The program that asked will ask again.
        }
    }

    private async Task ServeAsync(MdnsLoopbackSocket socket)
    {
        try
        {
            while (true)
            {
                if (await socket.ReceiveAsync(_stop.Token) is not var (packet, sender)) continue;
                if (MdnsQuestion.Read(packet) is not { } question) continue;
                foreach (var answer in _zone.Answer(question)) await SendAsync(socket, answer, sender);
            }
        }
        catch (OperationCanceledException) when (_stop.IsCancellationRequested)
        {
            // Asked to stop.
        }
    }
}
