namespace PrinterApp.Devices.Status;

/// <summary>What a printer says of itself at one moment. Holds facts and never sentences: the interface words them.</summary>
/// <param name="Conditions">The most serious first.</param>
public sealed record PrinterStatus(
    PrinterState State,
    IReadOnlyList<Condition> Conditions,
    IReadOnlyList<TrayStatus> Trays,
    IReadOnlyList<Supply> Supplies,
    DateTimeOffset SeenAt)
{
    /// <summary>Null when it does not say.</summary>
    public bool? AcceptsJobs { get; init; }

    /// <summary>The most serious thing it tells is nothing that the app knows. Its own words may then say more.</summary>
    /// <remarks>It has one message for everything: next to a cause that is known and as serious, it is probably about that one.</remarks>
    public bool IsUnexplained
    {
        get
        {
            var worst = Conditions.Select(c => c.Severity).DefaultIfEmpty().Max();
            return worst != ConditionSeverity.Information && Conditions.Where(c => c.Severity == worst).All(c => c.Kind == ConditionKind.Other);
        }
    }

    /// <summary>Its own words for what happens, in its own language. To be shown as they are, and never logged: they may hold a name.</summary>
    public string? Message { get; init; }

    public static PrinterStatus Empty(PrinterState state, DateTimeOffset seenAt) => new(state, [], [], [], seenAt);

    /// <summary>Completes the status with levels read elsewhere.</summary>
    internal PrinterStatus WithSupplies(IReadOnlyList<Supply> supplies) =>
        this with { Supplies = supplies, Conditions = [.. Conditions.Select(c => ConditionReader.Locate(c, Trays, supplies))] };

    /// <summary>For a printer that hid its state: keeps what it did say when the other source does not know it.</summary>
    internal PrinterStatus CompletedBy(PrinterStatus other)
    {
        var trays = other.Trays.Count > 0 ? other.Trays : Trays;
        var supplies = other.Supplies.Any(s => s.Percent is not null) || Supplies.Count == 0 ? other.Supplies : Supplies;
        var conditions = other.Conditions.Count > 0 ? other.Conditions : Conditions;
        return this with
        {
            State = other.State,
            Trays = trays,
            Supplies = supplies,
            Conditions = [.. conditions.Select(c => ConditionReader.Locate(c, trays, supplies))],
            Message = Message ?? other.Message,
        };
    }

    public override string ToString() => $"{State}: {string.Join(", ", Conditions)}";
}
