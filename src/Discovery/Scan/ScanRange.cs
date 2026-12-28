using System.Buffers.Binary;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using PrinterApp.Discovery.Mdns;

namespace PrinterApp.Discovery.Scan;

/// <summary>Consecutive IPv4 addresses to scan. Always private, and never more than <see cref="MaximumCount"/>.</summary>
public sealed class ScanRange
{
    public const int MaximumCount = 1024;

    private readonly uint _first, _last;

    private ScanRange(uint first, uint last) => (_first, _last) = (first, last);

    public int Count => (int)(_last - _first + 1);

    public IEnumerable<IPAddress> Addresses
    {
        get
        {
            for (var i = 0; i < Count; i++) yield return Address(_first + (uint)i);
        }
    }

    /// <summary>The 256 addresses around each address of this machine, whatever the real size of the network.</summary>
    public static IReadOnlyList<ScanRange> Local() => Around(MdnsLink.Active().Select(l => l.Address));

    /// <summary>Reads "192.168.1.0/24", "192.168.1.10-192.168.1.50" or "192.168.1.20".</summary>
    /// <returns>Null when the text is not a range, or when the range is public or too large.</returns>
    public static ScanRange? TryParse(string text)
    {
        text = text.Trim();
        if (text.Contains('/')) return ParseNetwork(text);
        var ends = text.Split('-', StringSplitOptions.TrimEntries);
        return ends.Length <= 2 && Number(ends[0]) is { } first && Number(ends[^1]) is { } last ? Create(first, last) : null;
    }

    internal static IReadOnlyList<ScanRange> Around(IEnumerable<IPAddress> addresses) =>
    [
        .. addresses.Where(a => a.AddressFamily == AddressFamily.InterNetwork)
            .Select(a => BinaryPrimitives.ReadUInt32BigEndian(a.GetAddressBytes()) & 0xFFFFFF00)
            .Distinct()
            .Select(network => Create(network + 1, network + 254))
            .OfType<ScanRange>(),
    ];

    private static ScanRange? ParseNetwork(string text)
    {
        var parts = text.Split('/');
        if (parts.Length != 2 || Number(parts[0]) is not { } address) return null;
        if (parts[1].StartsWith('0') || !byte.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var length) || length is 0 or > 32) return null;
        var hosts = uint.MaxValue >> length;
        if (length == 32) hosts = 0;
        var (first, last) = (address & ~hosts, address | hosts);
        // The first and the last address of a network belong to no device.
        return hosts > 1 ? Create(first + 1, last - 1) : Create(first, last);
    }

    private static ScanRange? Create(uint first, uint last)
    {
        if (last < first || last - first >= MaximumCount) return null;
        // Both ends in the same private block: so is everything in between.
        return PrivateNetworks.All.Any(n => n.Contains(Address(first)) && n.Contains(Address(last))) ? new(first, last) : null;
    }

    /// <summary>
    /// Four plain decimal numbers are required: elsewhere "10" alone is read as 0.0.0.10, and "010" as 8.
    /// </summary>
    private static uint? Number(string text)
    {
        var parts = text.Split('.');
        if (parts.Length != 4) return null;
        uint number = 0;
        foreach (var part in parts)
        {
            if (part is ['0', _, ..] || !byte.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var value)) return null;
            number = (number << 8) | value;
        }
        return number;
    }

    private static IPAddress Address(uint number)
    {
        var bytes = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(bytes, number);
        return new(bytes);
    }
}
