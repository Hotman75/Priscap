namespace PrinterApp.Discovery;

/// <summary>One way of finding devices. Nothing is sent before the enumeration starts.</summary>
public interface IDiscoverySource
{
    /// <summary>Gives each service as it is seen, possibly several times. Ends by itself.</summary>
    IAsyncEnumerable<Sighting> FindAsync(CancellationToken cancellationToken = default);
}
