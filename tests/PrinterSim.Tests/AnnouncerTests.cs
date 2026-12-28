using System.Net;
using System.Net.Sockets;
using System.Text;
using PrinterApp.PrinterSim.Announcing;

namespace PrinterApp.PrinterSim.Tests;

/// <summary>On groups and ports that nobody else uses, and on the loopback alone.</summary>
public sealed class AnnouncerTests
{
    private static readonly IPAddress Group = IPAddress.Parse("239.255.57.41");

    /// <summary>"_ipp._tcp.local", PTR, IN.</summary>
    private static readonly byte[] Question =
        [0, 1, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 4, .. "_ipp"u8, 4, .. "_tcp"u8, 5, .. "local"u8, 0, 0, 12, 0, 1];

    private static AnnouncedService Service(string name, int texts) =>
        new(name, "_ipp._tcp", [], 1, Enumerable.Range(0, texts).ToDictionary(i => $"{i:D3}", i => new string('x', i == 255 ? 250 : 251)));

    [Fact]
    public async Task An_answer_that_cannot_be_sent_does_not_stop_the_others()
    {
        // More than a UDP packet can hold: the system refuses to send it.
        await using var announcer = new MdnsAnnouncer([Service("Large", 256), Service("Small", 1)], isTerse: false, [new(Group, 45743)]);
        using var client = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        using var patience = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        patience.CancelAfter(TimeSpan.FromSeconds(10));
        for (var i = 0; i < 2; i++)
        {
            await client.SendAsync(Question, new IPEndPoint(IPAddress.Loopback, 45743), patience.Token);
            var answer = await client.ReceiveAsync(patience.Token);
            Assert.Contains("Small", Encoding.Latin1.GetString(answer.Buffer), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Everything_is_released_even_after_a_failure()
    {
        var announcer = new MdnsAnnouncer([], isTerse: false, [new(Group, 45744), new(Group, 45745)]);
        announcer.Sockets[0].Dispose(); // its loop fails
        await Task.Delay(200, TestContext.Current.CancellationToken); // asked to stop before it fails, it would only stop
        await Record.ExceptionAsync(async () => await announcer.DisposeAsync());
        Assert.Throws<ObjectDisposedException>(() => announcer.Sockets[1].Socket.Available);
    }
}
