namespace PrinterApp.App.Upkeep;

/// <summary>What is kept of the care of one printer.</summary>
/// <param name="Cleanings">When the last ones ended.</param>
/// <param name="Started">The cleaning that the user has not declared over.</param>
internal sealed record UpkeepRecord(IReadOnlyList<DateTimeOffset> Cleanings, StartedCleaning? Started, DateTimeOffset? RemindAt)
{
    public static UpkeepRecord Empty { get; } = new([], null, null);

    public bool IsEmpty => Cleanings.Count == 0 && Started is null && RemindAt is null;

    /// <summary>A damaged file may hold anything.</summary>
    public bool IsWhole => Cleanings is not null && Started is null or { Levels: not null } && (Started?.Levels.All(l => l is { Name: not null, Colors: not null }) ?? true);
}

internal sealed record StartedCleaning(DateTimeOffset At, IReadOnlyList<SupplyLevel> Levels);

internal sealed record SupplyLevel(string Name, IReadOnlyList<string> Colors, int Percent)
{
    public bool IsOf(SupplyLevel other) => Name == other.Name && Colors.SequenceEqual(other.Colors);
}
