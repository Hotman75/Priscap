using PrinterApp.Ipp.Wire;

namespace PrinterApp.PrinterSim.Printing;

/// <summary>The job attributes a client sent, sorted by what the printer does with them (RFC 8011, section 4.1.7).</summary>
/// <param name="Kept">What the job will be printed with.</param>
/// <param name="Refused">An unknown attribute has the value "unsupported"; a refused value is as sent; of a collection, only the refused members.</param>
/// <param name="Conflicting">All those that take part in a conflict.</param>
/// <param name="Substituted">Those of them that the printer replaces.</param>
internal sealed record TicketCheck(IppAttributes Kept, IppAttributes Refused, IppAttributes Conflicting, IppAttributes Substituted)
{
    public static TicketCheck Run(IppAttributes ticket, IppAttributes printer, bool checksMediaSize)
    {
        var accepted = new IppAttributes();
        var refused = new IppAttributes();
        foreach (var attribute in ticket) Sort(attribute, printer, checksMediaSize, accepted, refused);

        var (names, replacements) = JobConstraints.Find(accepted, printer);
        var conflicting = Select(ticket, names.Contains);
        var substituted = Select(conflicting, replacements.Contains);
        if (substituted.Count == 0) substituted = conflicting;

        var kept = new IppAttributes();
        foreach (var (name, values) in accepted)
        {
            if (!substituted.Contains(name)) kept.Add(name, values);
            else if (replacements.Contains(name)) kept.Add(name, replacements[name]);
        }
        return new(kept, refused, conflicting, substituted);
    }

    private static IppAttributes Select(IppAttributes source, Func<string, bool> isChosen)
    {
        var chosen = new IppAttributes();
        foreach (var (name, values) in source.Where(a => isChosen(a.Name))) chosen.Add(name, values);
        return chosen;
    }

    private static void Sort(IppAttribute attribute, IppAttributes printer, bool checksMediaSize, IppAttributes accepted, IppAttributes refused)
    {
        var (name, values) = attribute;
        if (!printer.Contains($"{name}-supported"))
        {
            if (printer.Lists("job-creation-attributes-supported", name)) accepted.Add(name, values);
            else refused.Add(name, IppValue.OutOfBand(IppTag.Unsupported));
            return;
        }
        List<IppValue> good = [], bad = [];
        foreach (var value in values)
        {
            if (name == "media-col" && value.Members is { } members)
            {
                var (acceptedMembers, refusedMembers) = SortMediaCol(members, printer, checksMediaSize);
                if (acceptedMembers.Count > 0) good.Add(IppValue.Collection(acceptedMembers));
                if (refusedMembers.Count > 0) bad.Add(IppValue.Collection(refusedMembers));
            }
            else
            {
                (name != "media-col" && IsAccepted(name, value, printer) ? good : bad).Add(value);
            }
        }
        if (good.Count > 0) accepted.Add(name, good);
        if (bad.Count > 0) refused.Add(name, bad);
    }

    private static (IppAttributes Accepted, IppAttributes Refused) SortMediaCol(IppAttributes members, IppAttributes printer, bool checksMediaSize)
    {
        IppAttributes accepted = new(), refused = new();
        foreach (var (name, values) in members)
        {
            if (!printer.Lists("media-col-supported", name)) refused.Add(name, IppValue.OutOfBand(IppTag.Unsupported));
            else if ((name == "media-size" && !checksMediaSize) || !printer.Contains($"{name}-supported")) accepted.Add(name, values);
            else (values.All(v => IsAccepted(name, v, printer)) ? accepted : refused).Add(name, values);
        }
        return (accepted, refused);
    }

    private static bool IsAccepted(string name, IppValue value, IppAttributes printer)
    {
        var supported = printer[$"{name}-supported"];
        if (name == "media") return value.AsText() is { } media && MediaNames.IsSupported(media, [.. supported.Select(v => v.ToString())]);
        // Some lists only say yes or no, such as "page-ranges-supported".
        if (supported is [var single] && single.AsBoolean() is { } answer && value.AsBoolean() is null) return answer;
        return ValueMatch.IsAccepted(value, supported);
    }
}
