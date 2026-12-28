using PrinterApp.Ipp.Wire;

namespace PrinterApp.PrinterSim.Printing;

/// <summary>Compares a requested value with those a printer announces.</summary>
internal static class ValueMatch
{
    /// <summary>
    /// A keyword and a name with the same text are the same choice, and so are an integer and an enum:
    /// clients mix them up and printers accept it.
    /// </summary>
    public static bool AreSame(IppValue one, IppValue other)
    {
        if (one.IsOutOfBand || other.IsOutOfBand) return one.Tag == other.Tag;
        if (one.AsInteger() is { } number) return number == other.AsInteger();
        if (one.AsText() is { } text) return text == other.AsText();
        return one.Members is null && other.Members is null && one.Tag == other.Tag && one.Raw.Span.SequenceEqual(other.Raw.Span);
    }

    public static bool IsAccepted(IppValue value, IReadOnlyList<IppValue> supported) => supported.Any(s => IsAccepted(value, s));

    private static bool IsAccepted(IppValue value, IppValue supported)
    {
        if (value.Members is { } members)
        {
            // A collection is accepted if each of its members is, within a same supported collection.
            return supported.Members is { } allowed && members.All(m => m.Values.All(v => IsAccepted(v, allowed[m.Name])));
        }
        return value.AsInteger() is { } number && supported.AsRange() is { } range
            ? number >= range.Lower && number <= range.Upper
            : AreSame(value, supported);
    }
}
