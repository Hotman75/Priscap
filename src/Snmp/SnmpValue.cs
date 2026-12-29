using System.Text;
using System.Text.Unicode;

namespace PrinterApp.Snmp;

/// <summary>A number or bytes; the other types are not used by printers for what is read here.</summary>
public sealed record SnmpValue(int? Number, ReadOnlyMemory<byte> Bytes)
{
    /// <summary>Without the zeros some devices put at the end. Older ones do not write in UTF-8.</summary>
    public string Text => (Utf8.IsValid(Bytes.Span) ? Encoding.UTF8 : Encoding.Latin1).GetString(Bytes.Span).TrimEnd('\0').Trim();

    /// <summary>What is read may be private.</summary>
    public override string ToString() => Number is null ? $"{Bytes.Length} bytes" : "number";
}
