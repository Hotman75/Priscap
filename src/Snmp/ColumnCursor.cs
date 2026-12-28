using Lextm.SharpSnmpLib;

namespace PrinterApp.Snmp;

/// <summary>Where the reading of one column is, and what it gave so far.</summary>
internal sealed class ColumnCursor(string column, int maximumRows)
{
    private readonly string _prefix = new ObjectIdentifier(column) + ".";
    private readonly List<KeyValuePair<string, SnmpValue>> _rows = [];

    /// <summary>What to ask the next value of.</summary>
    public ObjectIdentifier Current { get; private set; } = new(column);

    public bool IsAtEnd { get; private set; }

    public IReadOnlyList<KeyValuePair<string, SnmpValue>> Rows => _rows;

    /// <param name="next">Null when the device has nothing more.</param>
    public void Accept(Variable? next)
    {
        // An identifier that does not move forward would never end.
        if (next is null or { Data: EndOfMibView or NoSuchObject or NoSuchInstance } || next.Id.CompareTo(Current) <= 0
            || !next.Id.ToString().StartsWith(_prefix, StringComparison.Ordinal))
        {
            IsAtEnd = true;
            return;
        }
        _rows.Add(new(next.Id.ToString()[_prefix.Length..], Convert(next.Data)));
        Current = next.Id;
        IsAtEnd = _rows.Count >= maximumRows;
    }

    private static SnmpValue Convert(ISnmpData data) => data switch
    {
        Integer32 number => new(number.ToInt32(), default),
        Gauge32 gauge when gauge.ToUInt32() <= int.MaxValue => new((int)gauge.ToUInt32(), default),
        OctetString text => new(null, text.GetRaw()),
        _ => new(null, default),
    };
}
