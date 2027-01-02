using System.Text.RegularExpressions;

namespace PrinterApp.Devices.Status;

/// <summary>What to ask for in a shop. Only what the printer says is told: a wrong reference costs the price of a cartridge.</summary>
public static partial class SupplyReference
{
    /// <summary>The reference that the maker put in the name of the cartridge, whatever the brand. Null when there is none, or several.</summary>
    public static string? InName(string name)
    {
        var found = Reference().Matches(name).Where(m => !IsMaybeCut(name, m)).Select(m => m.Value).Distinct().ToList();
        return found is [var only] ? only : null;
    }

    /// <summary>The end of a name that was too long may have lost a letter.</summary>
    private static bool IsMaybeCut(string name, Match match) => name.Length >= DeviceWords.LongestName && match.Index + match.Length == name.Length;

    /// <summary>
    /// The families of references of the makers, and nothing that only looks like one: many names also hold the model of the
    /// printer (M404, C405, MFC-L2710DW). Brother; HP; Samsung; Kyocera; Canon; Epson; Xerox.
    /// </summary>
    [GeneratedRegex(@"(?<![\w/-])(?:
        (?:TN|LC)-?[0-9]{2,4}(?:XL|XXL)?(?:BK|C|M|Y)?
        |DR-?[0-9]{3,4}(?:CL)?
        |C[BCEFN][0-9]{3}[A-Z]{1,2}|W[0-9]{4}[A-Z]{1,2}|Q[0-9]{4}[AX]
        |(?:MLT|CLT)-[A-Z][0-9]{3,4}[A-Z]?
        |TK-?[0-9]{3,4}[A-Z]{0,2}
        |(?:PG|CL|CLI|PGI|PFI|GI)-[0-9]{2,4}(?:XL|XXL)?(?:PGBK|BK|C|M|Y)?
        |C13T[0-9]{6}|T[0689][0-9]{3}
        |[0-9]{3}R[0-9]{5}
        )(?![\w/-])", RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex Reference();
}
