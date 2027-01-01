using System.Net;
using System.Net.Sockets;
using PrinterApp.Devices.Pages;
using PrinterApp.Discovery.Probing;

namespace PrinterApp.Devices.Tests;

public sealed class DevicePageSearchTests : IDisposable
{
    private static readonly ProbeOptions Quick = new() { AnswerTimeout = TimeSpan.FromMilliseconds(300) };

    private readonly TcpListener _device = new(IPAddress.Loopback, 0);
    private readonly List<TcpClient> _visitors = [];
    private int _visits;

    public DevicePageSearchTests() => _device.Start();

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private string Host => $"127.0.0.1:{((IPEndPoint)_device.LocalEndpoint).Port}";

    [Fact]
    public async Task A_page_that_wakes_up_late_is_found()
    {
        // The first round asks twice: in the clear, then encrypted.
        _ = AnswerAsync(visit => visit <= 2 ? null : "200 OK");
        var page = await new DevicePageSearch([Host], [], Quick).FindAsync(Cancel);
        Assert.Equal($"http://{Host}/", page?.AbsoluteUri);
    }

    [Fact]
    public async Task A_page_that_stays_silent_is_given_up()
    {
        _ = AnswerAsync(_ => null);
        Assert.Null(await new DevicePageSearch([Host], [], Quick) { Patience = TimeSpan.FromSeconds(4) }.FindAsync(Cancel));
        Assert.True(_visits > 2);
    }

    [Fact]
    public async Task A_device_that_says_it_has_no_page_is_not_asked_again()
    {
        _ = AnswerAsync(_ => "404 Not Found");
        Assert.Null(await new DevicePageSearch([Host], [], Quick).FindAsync(Cancel));
        Assert.Equal(2, _visits);
    }

    [Fact]
    public async Task Only_the_silent_address_is_asked_again()
    {
        using var refusing = new DevicePageSearchTests();
        _ = refusing.AnswerAsync(_ => "404 Not Found");
        _ = AnswerAsync(visit => visit <= 2 ? null : "200 OK");
        var page = await new DevicePageSearch([refusing.Host, Host], [], Quick).FindAsync(Cancel);
        Assert.Equal($"http://{Host}/", page?.AbsoluteUri);
        Assert.Equal(2, refusing._visits);
    }

    public void Dispose()
    {
        _device.Dispose();
        foreach (var visitor in _visitors) visitor.Dispose();
    }

    /// <param name="status">What each visit gets; null for silence.</param>
    private async Task AnswerAsync(Func<int, string?> status)
    {
        while (true)
        {
            TcpClient visitor;
            try { visitor = await _device.AcceptTcpClientAsync(Cancel); }
            catch (Exception ex) when (ex is SocketException or ObjectDisposedException or OperationCanceledException or InvalidOperationException) { return; }
            _visitors.Add(visitor);
            if (status(++_visits) is not { } answer) continue;
            var stream = visitor.GetStream();
            _ = await stream.ReadAsync(new byte[4096], Cancel);
            await stream.WriteAsync(System.Text.Encoding.ASCII.GetBytes($"HTTP/1.1 {answer}\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"), Cancel);
            visitor.Close();
        }
    }
}
