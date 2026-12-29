using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Devices.Usage;

namespace PrinterApp.App.Ink;

/// <summary>Sets what the cartridges of a printer cost each month next to the offers that the user typed.</summary>
internal sealed class CostComparing(LevelLedger levels, PageCosting costs, OfferStore offers)
{
    /// <summary>Beyond ten years, the printer will not last until then.</summary>
    private const int MostMonths = 120;

    private const int MostPages = 1_000_000;

    /// <param name="supplies">As last read. When they are not known, those of the ledger are used.</param>
    /// <param name="isCounterMissing">The printer was asked for its number of pages, and did not tell it.</param>
    public CostComparison Of(Guid printer, IReadOnlyList<PrinterSupply> supplies, bool isCounterMissing)
    {
        var known = costs.Of(printer, supplies, isCounterMissing);
        var pace = levels.PaceOf(printer);
        // A cartridge that never told its level costs something too: without it, the total would be too low.
        var isPartial = (supplies.Count > 0 ? supplies.Count(CartridgeLevel.IsCartridge) : levels.CountOf(printer)) > known.Cartridges.Count;
        var state = isPartial ? CostComparisonState.Unmeasured : StateOf(known, pace);
        var spending = state == CostComparisonState.Ready ? Spending(known.Cartridges, pace!.Value) : null;
        var typed = offers.Of(printer, known.Currency);
        return new(known.Currency, state, levels.SinceOf(printer)?.ToUnixTimeMilliseconds(), spending, typed,
            spending is null ? null : PlanOf(spending, typed), spending is null ? null : TankOf(spending, typed));
    }

    public void SetOffers(Guid printer, CostOffers typed)
    {
        if (typed is null || !IsValid(typed)) throw new BridgeException(BridgeErrorCodes.InvalidRequest);
        offers.Set(printer, typed, PageCosting.Currency());
    }

    /// <summary>Free ink and a free printer can be compared too.</summary>
    internal static bool IsValid(CostOffers offers) =>
        offers.PlanPages is null or (> 0 and <= MostPages)
        && new[] { offers.PlanPrice, offers.TankPrice, offers.TankPageCost }.All(p => p is null or (>= 0 and <= PageCosting.HighestPrice));

    private static CostComparisonState StateOf(PageCosts known, double? pace) =>
        !known.CountsPages || known.Cartridges.Count == 0 ? CostComparisonState.Unmeasured
        : pace is null ? CostComparisonState.Early
        // A price in another currency cannot be added to the others.
        : known.Cartridges.Any(c => c.Price?.Currency != known.Currency) ? CostComparisonState.Unpriced
        : known.Cartridges.Any(c => c.Pages is null) ? CostComparisonState.LevelsTooHigh
        : CostComparisonState.Ready;

    private static MonthlySpending Spending(IReadOnlyList<CartridgeCost> cartridges, double pace)
    {
        List<SpendingShare> shares = [.. cartridges.Select(c => new SpendingShare(c.Cartridge, c.Name, c.Kind, c.Colors, c.Price!.Amount / c.Pages!.Value))];
        var perPage = shares.Sum(s => s.PerPage);
        return new(perPage * pace, pace, perPage, shares);
    }

    private static PlanVerdict? PlanOf(MonthlySpending spending, CostOffers typed) =>
        typed is { PlanPrice: { } price, PlanPages: { } pages }
            ? new(Math.Max(0, (int)Math.Min(int.MaxValue, Math.Round(spending.PagesPerMonth)) - pages), spending.PerMonth - price)
            : null;

    private static TankVerdict? TankOf(MonthlySpending spending, CostOffers typed)
    {
        if (typed is not { TankPrice: { } price, TankPageCost: { } perPage }) return null;
        var isCheaper = perPage < spending.PerPage;
        var months = isCheaper ? price / ((spending.PerPage - perPage) * spending.PagesPerMonth) : double.PositiveInfinity;
        return new(isCheaper, months <= MostMonths ? (int)Math.Ceiling(months) : null);
    }
}
