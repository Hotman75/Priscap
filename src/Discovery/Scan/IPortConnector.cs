using System.Net;

namespace PrinterApp.Discovery.Scan;

public interface IPortConnector
{
    /// <summary>Opens a connection, sends nothing, and closes it.</summary>
    /// <returns>Whether the port is open.</returns>
    Task<bool> IsOpenAsync(IPEndPoint endpoint, CancellationToken cancellationToken);
}
