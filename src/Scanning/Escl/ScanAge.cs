namespace PrinterApp.Scanning.Escl;

/// <summary>Understands the age of a scan: it should be in seconds, but some HP scanners count sixtieths of a second.</summary>
internal static class ScanAge
{
    private const int Sixtieths = 60;

    /// <summary>The clock of a scanner is not exact.</summary>
    private const double Drift = 0.1;

    /// <summary>The scanner reads its clock somewhere between a request and its answer, hence two limits.</summary>
    /// <param name="shortest">From the first answer to the second request.</param>
    /// <param name="longest">From the first request to the second answer.</param>
    /// <returns>The age at the second reading, or null when it grows like neither unit, or like both.</returns>
    public static TimeSpan? Of(int first, int second, TimeSpan shortest, TimeSpan longest)
    {
        if (first < 0 || second < first) return null;
        var growth = second - first;
        return (Fits(growth, 1, shortest, longest), Fits(growth, Sixtieths, shortest, longest)) switch
        {
            (true, false) => TimeSpan.FromSeconds(second),
            (false, true) => TimeSpan.FromSeconds((double)second / Sixtieths),
            _ => null,
        };
    }

    /// <summary>A whole number may be one too many or too few.</summary>
    private static bool Fits(int growth, int perSecond, TimeSpan shortest, TimeSpan longest) =>
        growth >= (shortest.TotalSeconds * perSecond * (1 - Drift)) - 1 && growth <= (longest.TotalSeconds * perSecond * (1 + Drift)) + 1;
}
