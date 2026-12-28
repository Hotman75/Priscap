using System.Net;

namespace PrinterApp.Discovery.Mdns;

public enum DnsRecordType : ushort
{
    A = 1,
    Ptr = 12,
    Txt = 16,
    Aaaa = 28,
    Srv = 33,
    Any = 255,
}

public sealed record DnsQuestion(DnsName Name, DnsRecordType Type);

/// <summary>The content of a record; <see cref="DnsUnknown"/> for the types that are of no use here.</summary>
public abstract record DnsData;

public sealed record DnsPointer(DnsName Target) : DnsData;

public sealed record DnsService(ushort Priority, ushort Weight, ushort Port, DnsName Target) : DnsData;

public sealed record DnsText(IReadOnlyList<ReadOnlyMemory<byte>> Strings) : DnsData;

public sealed record DnsAddress(IPAddress Address) : DnsData;

public sealed record DnsUnknown : DnsData;

/// <param name="Ttl">In seconds; 0 means that the record is withdrawn.</param>
public sealed record DnsRecord(DnsName Name, DnsRecordType Type, uint Ttl, DnsData Data);

/// <param name="Records">Answers, authorities and additional records alike: mDNS treats them the same.</param>
public sealed record DnsMessage(ushort Id, bool IsResponse, IReadOnlyList<DnsQuestion> Questions, IReadOnlyList<DnsRecord> Records)
{
    /// <summary>The longest message allowed by RFC 6762, section 17.</summary>
    public const int MaximumLength = 9000;
}
