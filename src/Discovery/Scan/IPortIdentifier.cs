using System.Net;

namespace PrinterApp.Discovery.Scan;

public interface IPortIdentifier
{
    /// <summary>Reads what is behind an open port, on this port only.</summary>
    /// <param name="waitTurn">To be awaited before each new connection: it keeps the scan slow.</param>
    /// <returns>Null when it is neither a printer nor a scanner.</returns>
    Task<Sighting?> IdentifyAsync(IPEndPoint endpoint, Func<Task> waitTurn, CancellationToken cancellationToken);
}
