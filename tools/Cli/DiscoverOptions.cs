using System.Globalization;
using PrinterApp.Discovery.Probing;
using PrinterApp.Discovery.Scan;

namespace PrinterApp.Cli;

/// <param name="Loopback">Only this machine: for simulated printers.</param>
internal sealed record DiscoverOptions(bool Loopback, TimeSpan Duration, bool Json)
{
    /// <summary>Asked directly, over IPP, eSCL and mDNS, in addition to listening.</summary>
    public DeviceAddress? Address { get; private init; }

    /// <summary>Scanned in addition to listening. Never without being asked.</summary>
    public ScanRange? Range { get; private init; }

    private const int DefaultSeconds = 10, MaximumSeconds = 600;

    public static DiscoverOptions? TryParse(ReadOnlySpan<string> args)
    {
        var options = new DiscoverOptions(false, TimeSpan.FromSeconds(DefaultSeconds), false);
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--loopback":
                    options = options with { Loopback = true };
                    break;
                case "--json":
                    options = options with { Json = true };
                    break;
                case "--seconds" when i + 1 < args.Length
                    && int.TryParse(args[++i], NumberStyles.None, CultureInfo.InvariantCulture, out var seconds) && seconds is > 0 and <= MaximumSeconds:
                    options = options with { Duration = TimeSpan.FromSeconds(seconds) };
                    break;
                case "--address" when i + 1 < args.Length && DeviceAddress.TryParse(args[++i]) is { } address:
                    options = options with { Address = address };
                    break;
                case "--scan" when i + 1 < args.Length && ScanRange.TryParse(args[++i]) is { } range:
                    options = options with { Range = range };
                    break;
                default:
                    return null;
            }
        }
        return options;
    }
}
