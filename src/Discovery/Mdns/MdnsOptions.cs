using System.Net;

namespace PrinterApp.Discovery.Mdns;

public sealed record MdnsOptions
{
    public static IPEndPoint GroupV4 { get; } = new(IPAddress.Parse("224.0.0.251"), 5353);

    public static IPEndPoint GroupV6 { get; } = new(IPAddress.Parse("ff02::fb"), 5353);

    /// <summary>Where to ask. The active networks of the machine when null.</summary>
    public IReadOnlyList<MdnsLink>? Links { get; init; }

    public TimeSpan Duration { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Between two rounds of questions. Below four seconds, the Windows firewall
    /// keeps letting the answers in without any rule.
    /// </summary>
    public TimeSpan Interval
    {
        get;
        init => field = value > TimeSpan.Zero ? value : throw new ArgumentOutOfRangeException(nameof(value));
    } = TimeSpan.FromSeconds(3);

    /// <summary>Where a device that is asked directly listens.</summary>
    internal int DirectPort { get; init; } = 5353;

    /// <summary>Only this machine: for simulated printers.</summary>
    public static MdnsOptions LoopbackOnly { get; } = new() { Links = MdnsLink.Loopback };
}
