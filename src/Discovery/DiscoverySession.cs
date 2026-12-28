using System.Runtime.CompilerServices;
using System.Threading.Channels;

namespace PrinterApp.Discovery;

/// <summary>Runs several sources together and gives the list of devices each time something new is seen.</summary>
/// <param name="report">Told when a source fails; the others go on.</param>
public sealed class DiscoverySession(IReadOnlyList<IDiscoverySource> sources, Action<IDiscoverySource, Exception>? report = null)
{
    /// <summary>Beyond this, the sources wait for the reader.</summary>
    private const int Capacity = 256;

    public async IAsyncEnumerable<IReadOnlyList<DiscoveredDevice>> RunAsync([EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        // Leaving the enumeration early also stops the sources.
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var channel = Channel.CreateBounded<(int Source, Sighting Sighting)>(Capacity);
        var running = Task.WhenAll(sources.Select((_, i) => RunAsync(i, channel.Writer, stop.Token)))
            .ContinueWith(t => channel.Writer.TryComplete(t.Exception?.InnerException), TaskScheduler.Default);
        var seen = new SightingLog();
        try
        {
            while (await channel.Reader.WaitToReadAsync(cancellationToken))
            {
                var isNew = false;
                for (var i = 0; i < Capacity && channel.Reader.TryRead(out var found); i++) isNew |= seen.Add(found.Source, found.Sighting);
                if (isNew) yield return DeviceMerger.Merge(seen.Sightings);
            }
        }
        finally
        {
            await stop.CancelAsync();
            await running;
        }
    }

    private async Task RunAsync(int source, ChannelWriter<(int, Sighting)> found, CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var sighting in sources[source].FindAsync(cancellationToken)) await found.WriteAsync((source, sighting), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            report?.Invoke(sources[source], ex);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The reader already knows that it stopped.
        }
    }
}
