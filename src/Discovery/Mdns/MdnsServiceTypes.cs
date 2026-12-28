namespace PrinterApp.Discovery.Mdns;

/// <summary>The names under which printers and scanners announce themselves.</summary>
internal static class MdnsServiceTypes
{
    public static IReadOnlyDictionary<DnsName, ServiceType> All { get; } = new Dictionary<DnsName, ServiceType>
    {
        [DnsName.Parse("_ipp._tcp.local")] = ServiceType.Ipp,
        [DnsName.Parse("_ipps._tcp.local")] = ServiceType.Ipps,
        [DnsName.Parse("_uscan._tcp.local")] = ServiceType.Escl,
        [DnsName.Parse("_uscans._tcp.local")] = ServiceType.EsclSecure,
        [DnsName.Parse("_pdl-datastream._tcp.local")] = ServiceType.RawPort,
    };
}
