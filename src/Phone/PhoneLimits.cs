namespace PrinterApp.Phone;

/// <summary>What a phone may ask for.</summary>
/// <param name="LargestFile">In bytes.</param>
/// <param name="MostAtOnce">Requests answered at the same time.</param>
public sealed record PhoneLimits(long LargestFile = 200L << 20, int MostAtOnce = 8);
