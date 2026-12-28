using System.Runtime.CompilerServices;
using System.Threading.Channels;

namespace PrinterApp.Discovery;

/// <summary>Turns work that finds services into a stream of them.</summary>
internal static class SightingStream
{
    /// <summary>Beyond this, the work waits for the reader: a flood of packets does not fill the memory.</summary>
    private const int Capacity = 256;

    /// <summary>Starts the work with the enumeration, and stops it when the enumeration is left.</summary>
    public static async IAsyncEnumerable<Sighting> ReadAsync(
        Func<ChannelWriter<Sighting>, CancellationToken, Task> work, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var channel = Channel.CreateBounded<Sighting>(Capacity);
        var running = work(channel.Writer, stop.Token)
            .ContinueWith(t => channel.Writer.TryComplete(t.Exception?.InnerException), TaskScheduler.Default);
        try
        {
            await foreach (var sighting in channel.Reader.ReadAllAsync(cancellationToken)) yield return sighting;
        }
        finally
        {
            await stop.CancelAsync();
            await running;
        }
    }
}
