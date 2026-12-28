using System.Text;

namespace PrinterApp.Snmp;

/// <summary>A number or bytes; the other types are not used by printers for what is read here.</summary>
public sealed record SnmpValue(int? Number, ReadOnlyMemory<byte> Bytes)
{
    /// <summary>Without the zeros some devices put at the end.</summary>
    public string Text => Encoding.UTF8.GetString(Bytes.Span).TrimEnd('\0').Trim();

    /// <summary>What is read may be private.</summary>
    public override string ToString() => Number is null ? $"{Bytes.Length} bytes" : "number";
}
