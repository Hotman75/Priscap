using System.Diagnostics;
using System.Net.Sockets;
using System.Threading.Channels;

namespace PrinterApp.Discovery.Mdns;

/// <summary>Asks and listens on one socket, several times, since packets get lost.</summary>
internal static class MdnsConversation
{
    /// <summary>Between two questions about what is missing, whatever the devices send.</summary>
    public static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(20);

    private static readonly TimeSpan ShortestWait = TimeSpan.FromMilliseconds(1);

    /// <summary>Ends early, without any error, when the network does not carry the questions.</summary>
    public static async Task HoldAsync(
        Func<MdnsSocket> open, ServiceResolver resolver, MdnsOptions options, ChannelWriter<Sighting> found, CancellationToken cancellationToken)
    {
        try
        {
            using var socket = open();
            await ConverseAsync(socket, resolver, options, found, cancellationToken);
        }
        catch (SocketException)
        {
            // This network went away, or does not carry mDNS: the others go on.
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The reader already knows that it stopped.
        }
    }

    private static async Task ConverseAsync(
        MdnsSocket socket, ServiceResolver resolver, MdnsOptions options, ChannelWriter<Sighting> found, CancellationToken cancellationToken)
    {
        var clock = Stopwatch.StartNew();
        var mayAskAt = TimeSpan.Zero;
        for (var round = TimeSpan.Zero; round < options.Duration; round += options.Interval)
        {
            foreach (var question in resolver.StartRound()) await socket.AskAsync(question, cancellationToken);
            var end = round + options.Interval < options.Duration ? round + options.Interval : options.Duration;
            while (end - clock.Elapsed is var wait && wait > TimeSpan.Zero)
            {
                if (clock.Elapsed >= mayAskAt && resolver.Next() is { } question)
                {
                    await socket.AskAsync(question, cancellationToken);
                    mayAskAt = clock.Elapsed + Pause;
                }
                if (mayAskAt - clock.Elapsed is var pause && pause > TimeSpan.Zero && pause < wait) wait = pause;
                if (await ReceiveAsync(socket, wait > ShortestWait ? wait : ShortestWait, cancellationToken) is not { } message) continue;
                foreach (var sighting in resolver.Add(message)) await found.WriteAsync(sighting, cancellationToken);
            }
        }
    }

    private static async Task<DnsMessage?> ReceiveAsync(MdnsSocket socket, TimeSpan limit, CancellationToken cancellationToken)
    {
        using var wait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        wait.CancelAfter(limit);
        try
        {
            return await socket.ReceiveAsync(wait.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return null;
        }
    }
}
