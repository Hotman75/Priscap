namespace PrinterApp.Bridge.Contract;

/// <summary>What the cartridges of a printer cost each month, next to what else is sold.</summary>
/// <param name="Currency">The one of this computer, as three letters.</param>
/// <param name="Since">When the levels were first kept, in milliseconds since 1970. Null when they never were.</param>
/// <param name="Spending">Only when it is ready.</param>
/// <param name="Offers">What the user typed.</param>
/// <param name="Plan">Null until both values of the plan are known.</param>
/// <param name="Tank">Null until both values of the printer are known.</param>
public sealed record CostComparison(
    string Currency, CostComparisonState State, long? Since, MonthlySpending? Spending, CostOffers Offers, PlanVerdict? Plan, TankVerdict? Tank);

public enum CostComparisonState
{
    Ready,

    /// <summary>The printer does not tell its pages, or the level of each cartridge: it will never be ready.</summary>
    Unmeasured,

    /// <summary>The pages have not been followed for long enough.</summary>
    Early,

    /// <summary>The price of a cartridge is missing.</summary>
    Unpriced,

    /// <summary>The level of a cartridge has not fallen enough to tell how long it lasts.</summary>
    LevelsTooHigh,
}

/// <param name="PagesPerMonth">On average.</param>
/// <param name="PerPage">All the cartridges together.</param>
public sealed record MonthlySpending(double PerMonth, double PagesPerMonth, double PerPage, IReadOnlyList<SpendingShare> Shares);

/// <summary>What one cartridge adds to the cost of a page.</summary>
/// <param name="Name">The one the printer gives; it may be empty.</param>
/// <param name="Colors">As #RRGGBB.</param>
public sealed record SpendingShare(string Cartridge, string Name, PrinterSupplyKind Kind, IReadOnlyList<string> Colors, double PerPage);

/// <summary>Null for what was not typed.</summary>
/// <param name="PlanPrice">Of an ink subscription, each month.</param>
/// <param name="PlanPages">Included in it each month.</param>
/// <param name="TankPrice">Of a printer that is filled from bottles.</param>
/// <param name="TankPageCost">The ink of one of its pages, in whole units of the currency.</param>
public sealed record CostOffers(double? PlanPrice, int? PlanPages, double? TankPrice, double? TankPageCost);

/// <param name="MissingPages">Pages printed each month that the plan does not include. Zero when it is large enough.</param>
/// <param name="SavedPerMonth">Under zero when the plan costs more than the cartridges.</param>
public sealed record PlanVerdict(int MissingPages, double SavedPerMonth);

/// <param name="IsInkCheaper">Whether its ink costs less than the cartridges.</param>
/// <param name="Months">Before the printer has paid for itself. Null when that takes more than ten years.</param>
public sealed record TankVerdict(bool IsInkCheaper, int? Months);

/// <param name="Id">The printer.</param>
public sealed record OffersToCompare(string Id, CostOffers Offers);
