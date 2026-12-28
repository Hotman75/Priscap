using PrinterApp.Ipp.Wire;

namespace PrinterApp.PrinterSim.Printing;

/// <summary>Applies "job-constraints-supported" and "job-resolvers-supported" (PWG 5100.13).</summary>
internal static class JobConstraints
{
    private const string Resolver = "resolver-name";
    private const int Tolerance = 5; // hundredths of a millimetre, for the rounding of inches

    /// <returns>The names in conflict, and what the printer would put in their place.</returns>
    public static (HashSet<string> Names, IppAttributes Replacements) Find(IppAttributes ticket, IppAttributes printer)
    {
        var names = new HashSet<string>();
        var replacements = new IppAttributes();
        foreach (var constraint in printer["job-constraints-supported"].Select(c => c.Members).OfType<IppAttributes>())
        {
            var conditions = constraint.Where(c => c.Name != Resolver).ToList();
            if (!conditions.All(c => IsMet(c, ticket, printer))) continue;
            foreach (var (name, _) in conditions)
                names.UnionWith(name == "media" ? ((string[])["media", "media-col"]).Where(ticket.Contains) : [name]);
            var resolution = printer["job-resolvers-supported"].Select(r => r.Members)
                .FirstOrDefault(r => r?.Text(Resolver) is { } resolver && resolver == constraint.Text(Resolver));
            foreach (var (name, values) in resolution?.Where(a => a.Name != Resolver) ?? []) replacements.Add(name, values);
        }
        return (names, replacements);
    }

    private static bool IsMet(IppAttribute condition, IppAttributes ticket, IppAttributes printer) => condition.Name == "media"
        ? condition.Values.Any(v => v.AsText() is { } name && RequestedMedia(ticket, printer).Contains(name))
        : ticket[condition.Name].Any(asked => condition.Values.Any(v => ValueMatch.AreSame(asked, v)));

    /// <summary>The names of paper asked for by "media", or by the size in "media-col".</summary>
    private static HashSet<string> RequestedMedia(IppAttributes ticket, IppAttributes printer)
    {
        var names = ticket["media"].Select(v => v.ToString()).ToHashSet();
        foreach (var size in ticket["media-col"].SelectMany(c => c.Members?["media-size"] ?? []).Select(s => s.Members))
        {
            if (size?.Number("x-dimension") is not { } width || size.Number("y-dimension") is not { } height) continue;
            names.UnionWith(printer["media-supported"].Select(v => v.ToString()).Where(name =>
                !name.StartsWith("custom_", StringComparison.Ordinal) && MediaNames.Dimensions(name) is var (w, h)
                && Math.Abs(w - width) <= Tolerance && Math.Abs(h - height) <= Tolerance));
        }
        return names;
    }
}
