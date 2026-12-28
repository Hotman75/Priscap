using PrinterApp.Ipp.Wire;

namespace PrinterApp.Ipp.Client;

/// <summary>What the printer answered, whether it agreed or not.</summary>
public sealed class IppResponse(IppMessage message)
{
    private const ushort FirstFailure = 0x0100;

    public IppMessage Message { get; } = message;

    /// <summary>May be a value without a name in the enumeration.</summary>
    public IppStatus Status => (IppStatus)Message.Code;

    /// <summary>The printer did what was asked, perhaps without everything: see <see cref="Unsupported"/>.</summary>
    public bool IsSuccess => Message.Code < FirstFailure;

    /// <summary>A sentence written by the printer, for the technical details only.</summary>
    public string? StatusMessage => Message.Group(IppTag.OperationAttributes)["status-message"] is [var text, ..] ? text.AsText() : null;

    /// <summary>
    /// What the printer ignored or replaced. To be read even after a success: a printer may
    /// accept a job and drop the quality or the paper that was asked for.
    /// </summary>
    public IppAttributes Unsupported { get; } = Merge(message.GroupsOf(IppTag.UnsupportedAttributes));

    public IppAttributes Printer => Message.Group(IppTag.PrinterAttributes);

    public IppAttributes Job => Message.Group(IppTag.JobAttributes);

    public IEnumerable<IppAttributes> Jobs => Message.GroupsOf(IppTag.JobAttributes);

    private static IppAttributes Merge(IEnumerable<IppAttributes> groups)
    {
        var merged = new IppAttributes();
        foreach (var attribute in groups.SelectMany(g => g)) merged.Add(attribute.Name, attribute.Values);
        return merged;
    }
}
