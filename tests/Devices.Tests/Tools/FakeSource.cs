using System.Runtime.CompilerServices;
using PrinterApp.Discovery;

namespace PrinterApp.Devices.Tests.Tools;

/// <summary>Gives the same devices each time, or fails.</summary>
internal sealed class FakeSource(params DiscoveredDevice[] devices) : IDiscoverySource
{
    public Exception? Failure { get; init; }

    public async IAsyncEnumerable<Sighting> FindAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await Task.Yield();
        if (Failure is not null) throw Failure;
        foreach (var d in devices)
            foreach (var s in d.Services)
                yield return new Sighting(s, d.Addresses) { Name = d.Name, Model = d.Model, Uuid = d.Uuid, HostName = d.HostName, SerialNumber = d.SerialNumber };
    }
}
