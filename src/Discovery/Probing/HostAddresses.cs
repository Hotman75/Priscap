using System.Net;
using System.Net.Sockets;

namespace PrinterApp.Discovery.Probing;

internal static class HostAddresses
{
    /// <returns>Nothing when the name is unknown.</returns>
    public static async Task<IReadOnlyList<IPAddress>> ResolveAsync(string host, CancellationToken cancellationToken)
    {
        if (IPAddress.TryParse(host, out var ip)) return [ip];
        try
        {
            return await Dns.GetHostAddressesAsync(host, cancellationToken);
        }
        catch (SocketException)
        {
            return [];
        }
    }
}
