namespace PrinterApp.Bridge.Contract;

/// <summary>What may be left in the cartridges that the user refills.</summary>
/// <param name="CanCount">False when the printer does not tell how many pages it printed: nothing can be estimated.</param>
public sealed record RefillGuide(IReadOnlyList<RefillableCartridge> Cartridges, bool CanCount);

/// <param name="Key">Names the cartridge when the user says that it was refilled.</param>
/// <param name="FullPages">How many pages the ones before it printed. Null when they were not followed for long enough.</param>
/// <param name="Estimate">Null while the user did not say that it was refilled.</param>
public sealed record RefillableCartridge(PrinterSupply Supply, string Key, int? FullPages, RefillEstimate? Estimate);

/// <param name="At">When it was refilled, in milliseconds.</param>
/// <param name="PagesSince">Null when the printer no longer counts its pages in the same way.</param>
/// <param name="PagesLeft">An estimate, not a measurement. Null when it cannot be told.</param>
/// <param name="IsEnding">It is time to refill it again.</param>
public sealed record RefillEstimate(long At, long? PagesSince, long? PagesLeft, bool IsEnding);

/// <param name="Key">The one of <see cref="RefillableCartridge"/>.</param>
/// <param name="IsRefilled">It was just refilled. False stops the estimate.</param>
public sealed record RefillNoted(string Id, string Key, bool IsRefilled);
