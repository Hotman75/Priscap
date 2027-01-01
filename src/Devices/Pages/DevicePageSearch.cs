using System.Diagnostics;
using PrinterApp.Discovery;
using PrinterApp.Discovery.Probing;

namespace PrinterApp.Devices.Pages;

/// <summary>
/// Looks for the page of a device under each of its addresses. A printer just switched on may answer everything else
/// long before its page does: as long as one is silent it is asked again, for a while. One that says no is believed at once.
/// </summary>
public sealed class DevicePageSearch(IReadOnlyList<string> hosts, IReadOnlyList<DiscoveredService> services, ProbeOptions? options = null)
{
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(1);

    /// <summary>No new round begins after that.</summary>
    public TimeSpan Patience { get; init; } = TimeSpan.FromSeconds(30);

    /// <returns>Null when the device shows no page.</returns>
    public async Task<Uri?> FindAsync(CancellationToken cancellationToken)
    {
        var start = Stopwatch.GetTimestamp();
        var asked = hosts;
        while (true)
        {
            List<string> silent = [];
            foreach (var host in asked)
            {
                var answer = await new DevicePageFinder(host, services, options).FindAsync(cancellationToken);
                if (answer.Address is not null) return answer.Address;
                if (answer.IsSilent) silent.Add(host);
            }
            asked = silent;
            if (silent.Count == 0 || Stopwatch.GetElapsedTime(start) + Pause >= Patience) return null;
            await Task.Delay(Pause, cancellationToken);
        }
    }
}
