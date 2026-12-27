namespace PrinterApp.Ipp.Wire;

public readonly record struct IppVersion(byte Major, byte Minor)
{
    public override string ToString() => $"{Major}.{Minor}";
}

public sealed record IppGroup(IppTag Tag, IppAttributes Attributes);

/// <summary>A request or a response. <see cref="Code"/> is the operation or the status.</summary>
public sealed record IppMessage(IppVersion Version, ushort Code, int RequestId, IReadOnlyList<IppGroup> Groups)
{
    /// <summary>What follows the attributes: the document of a print request.</summary>
    public ReadOnlyMemory<byte> Document { get; init; }

    /// <summary>The first group of this kind, or an empty one.</summary>
    public IppAttributes Group(IppTag tag) => Groups.FirstOrDefault(g => g.Tag == tag)?.Attributes ?? new IppAttributes();

    /// <summary>One entry per job in the answer to Get-Jobs.</summary>
    public IEnumerable<IppAttributes> GroupsOf(IppTag tag) => Groups.Where(g => g.Tag == tag).Select(g => g.Attributes);
}
