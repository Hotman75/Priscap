using PrinterApp.Ipp.Wire;

namespace PrinterApp.Devices.Status;

/// <summary>Reads the state of a printer in its IPP attributes. Only those listed here are asked for.</summary>
internal static class IppStatusReader
{
    private const string State = "printer-state", Reasons = "printer-state-reasons", Accepts = "printer-is-accepting-jobs", Words = "printer-state-message",
        Tray = "printer-input-tray", SupplyDetails = "printer-supply", SupplyNames = "printer-supply-description",
        Names = "marker-names", Colors = "marker-colors", Types = "marker-types",
        Low = "marker-low-levels", High = "marker-high-levels", Levels = "marker-levels";

    private const int MostItems = 32;

    public static IReadOnlyList<string> Attributes { get; } =
        [State, Reasons, Accepts, Words, Tray, SupplyDetails, SupplyNames, Names, Colors, Types, Low, High, Levels];

    public static PrinterStatus Read(IppAttributes printer, DateTimeOffset now)
    {
        var state = (printer.TryGetFirst(State, out var value) ? value.AsInteger() : null) switch
        {
            3 => PrinterState.Ready,
            4 => PrinterState.Busy,
            5 => PrinterState.Stopped,
            _ => PrinterState.Unknown,
        };
        var trays = ReadTrays(printer);
        var supplies = ReadMarkers(printer);
        if (supplies.Count == 0) supplies = ReadSupplies(printer);
        return new(state, ConditionReader.Read(state, ReadReasons(printer), trays, supplies), trays, supplies, now)
        {
            AcceptsJobs = printer.TryGetFirst(Accepts, out var accepts) ? accepts.AsBoolean() : null,
            Message = DeviceWords.Message(Texts(printer, Words).FirstOrDefault()),
        };
    }

    public static IEnumerable<string> ReadReasons(IppAttributes printer) => Texts(printer, Reasons).OfType<string>();

    private static List<TrayStatus> ReadTrays(IppAttributes printer)
    {
        var trays = new List<TrayStatus>();
        foreach (var fields in Texts(printer, Tray).Take(MostItems).Select(t => DeviceWords.Fields(t ?? "")))
        {
            var name = DeviceWords.Short(fields.GetValueOrDefault("name", ""));
            // "auto" is the choice left to the printer, not a tray.
            if (fields.Count == 0 || name.Equals("auto", StringComparison.OrdinalIgnoreCase)) continue;
            var unit = fields.GetValueOrDefault("dimunit", "").ToLowerInvariant() switch { "micrometers" => 4, "tenthousandthsofinches" => 3, _ => 0 };
            var level = fields.Number("level");
            trays.Add(new(
                name,
                StandardLevels.TrayState(fields.Number("status"), level),
                StandardLevels.ToMicrometers(fields.Number("mediaxfeed"), unit),
                StandardLevels.ToMicrometers(fields.Number("mediafeed"), unit),
                StandardLevels.Percent(level, fields.Number("maxcapacity"))));
        }
        return trays;
    }

    private static List<Supply> ReadMarkers(IppAttributes printer)
    {
        var (names, colors, types) = (Texts(printer, Names), Texts(printer, Colors), Texts(printer, Types));
        var (levels, low, high) = (Numbers(printer, Levels), Numbers(printer, Low), Numbers(printer, High));
        var supplies = new List<Supply>();
        for (var i = 0; i < Math.Min(Math.Max(names.Count, levels.Count), MostItems); i++)
        {
            var kind = Supply.KindOf(names.Count > i && types.Count <= i ? names[i] : At(types, i));
            var percent = At(levels, i) is >= 0 and <= 100 and var level ? level : (int?)null;
            supplies.Add(Supply.Create(At(names, i), kind, SupplyColors.FromHex(At(colors, i)), percent, kind == SupplyKind.Waste ? At(high, i) : At(low, i)));
        }
        return supplies;
    }

    /// <summary>The newer form, which some printers have alone.</summary>
    private static List<Supply> ReadSupplies(IppAttributes printer)
    {
        var names = Texts(printer, SupplyNames);
        var supplies = new List<Supply>();
        foreach (var (i, text) in Texts(printer, SupplyDetails).Take(MostItems).Index())
        {
            var fields = DeviceWords.Fields(text ?? "");
            if (fields.Count == 0) continue;
            var kind = Supply.KindOf(fields.GetValueOrDefault("type"));
            var isPercent = fields.GetValueOrDefault("unit", "").Equals("percent", StringComparison.OrdinalIgnoreCase);
            var percent = StandardLevels.Percent(fields.Number("level"), fields.Number("maxcapacity"), isPercent ? 19 : null);
            supplies.Add(Supply.Create(
                At(names, i), kind, SupplyColors.FromName(fields.GetValueOrDefault("colorantname")), kind == SupplyKind.Waste ? StandardLevels.Filled(percent) : percent));
        }
        return supplies;
    }

    /// <summary>One entry per value, null when it is not a text: the lists go together by position.</summary>
    private static List<string?> Texts(IppAttributes printer, string name) =>
        [.. printer[name].Where(v => !v.IsOutOfBand).Select(v => v.Tag == IppTag.OctetString ? System.Text.Encoding.UTF8.GetString(v.Raw.Span) : v.AsText())];

    private static List<int?> Numbers(IppAttributes printer, string name) => [.. printer[name].Where(v => !v.IsOutOfBand).Select(v => v.AsInteger())];

    private static T? At<T>(List<T?> list, int place) => place < list.Count ? list[place] : default;
}
