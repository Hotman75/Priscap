using System.Net;
using System.Net.NetworkInformation;

namespace PrinterApp.Devices.Identity;

public interface IMacAddressReader
{
    /// <returns>Null when it cannot be known, for example behind a router.</returns>
    Task<PhysicalAddress?> ReadAsync(IPAddress address, CancellationToken cancellationToken);
}
