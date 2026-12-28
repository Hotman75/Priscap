namespace PrinterApp.Discovery.Mdns;

/// <summary>
/// A name as its labels, because the name of a printer may itself contain dots. Case is ignored.
/// </summary>
public sealed class DnsName(IReadOnlyList<string> labels) : IEquatable<DnsName>
{
    /// <summary>To be shown through <see cref="ToString"/>: they may hold bytes that are not text.</summary>
    public IReadOnlyList<string> Labels { get; } = labels;

    /// <summary>For names whose labels have no dot, such as "_ipp._tcp.local".</summary>
    public static DnsName Parse(string text) => new(text.Split('.'));

    /// <summary>This name under another one: "Printer" + "_ipp._tcp.local".</summary>
    public DnsName Under(DnsName parent) => new([.. Labels, .. parent.Labels]);

    public bool IsUnder(DnsName parent) =>
        Labels.Count > parent.Labels.Count
        && Labels.Skip(Labels.Count - parent.Labels.Count).SequenceEqual(parent.Labels, StringComparer.OrdinalIgnoreCase);

    public bool Equals(DnsName? other) => other is not null && Labels.SequenceEqual(other.Labels, StringComparer.OrdinalIgnoreCase);

    public override bool Equals(object? obj) => Equals(obj as DnsName);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var label in Labels) hash.Add(label, StringComparer.OrdinalIgnoreCase);
        return hash.ToHashCode();
    }

    public override string ToString() => string.Join('.', Labels.Select(DnsLabel.Show));
}
