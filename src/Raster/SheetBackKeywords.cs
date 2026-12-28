namespace PrinterApp.Raster;

/// <summary>Reads what a printer announces about the back of its sheets.</summary>
public static class SheetBackKeywords
{
    /// <param name="keyword">The value of pwg-raster-document-sheet-back.</param>
    /// <returns>Null for an unknown keyword.</returns>
    public static SheetBack? FromPwg(string? keyword) => keyword switch
    {
        "normal" => SheetBack.Normal,
        "flipped" => SheetBack.Flipped,
        "rotated" => SheetBack.Rotated,
        "manual-tumble" => SheetBack.ManualTumble,
        _ => null,
    };

    /// <summary>
    /// Apple does not publish the meaning of DM1 to DM4. This is the reading of CUPS (cups/ppd-cache.c). The printer
    /// recorded in tests/Fixtures agrees: it announces both "rotated" and DM3.
    /// </summary>
    /// <param name="keywords">The values of urf-supported.</param>
    /// <returns>Null if the printer announces no two-sided printing in this format.</returns>
    public static SheetBack? FromUrf(IEnumerable<string> keywords)
    {
        foreach (var keyword in keywords)
        {
            switch (keyword.ToUpperInvariant())
            {
                case "DM1": return SheetBack.Normal;
                case "DM2": return SheetBack.Flipped;
                case "DM3": return SheetBack.Rotated;
                case "DM4": return SheetBack.ManualTumble;
            }
        }
        return null;
    }
}
