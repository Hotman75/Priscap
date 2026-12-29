using PrinterApp.Snmp;

namespace PrinterApp.Devices.Status;

using Column = IReadOnlyDictionary<string, SnmpValue>;

/// <summary>Reads the state of a printer in the standard tables (RFC 2790 and RFC 3805).</summary>
internal sealed class SnmpStatusReader(SnmpReader reader, TimeProvider clock)
{
    private const string Device = "1.3.6.1.2.1.25.3.2.1.5", Printer = "1.3.6.1.2.1.25.3.5.1",
        TrayTable = "1.3.6.1.2.1.43.8.2.1", SupplyTable = "1.3.6.1.2.1.43.11.1.1", Colorant = "1.3.6.1.2.1.43.12.1.1.4",
        AlertTable = "1.3.6.1.2.1.43.18.1.1";

    private const int Receptacle = 4, Down = 5, Critical = 3;

    private static readonly int[] TrayColumns = [3, 4, 5, 9, 10, 11, 13], SupplyColumns = [3, 4, 5, 6, 7, 8, 9];

    /// <summary>One of the trays: the others may do.</summary>
    private const string OneTrayEmpty = "media-empty-warning";

    /// <summary>One bit each, from the highest bit of the first byte.</summary>
    private static readonly string[] Errors =
    [
        "media-low", "media-empty", "toner-low", "toner-empty", "door-open", "media-jam", "offline", "other",
        "input-tray-missing", "output-tray-missing", "marker-supply-missing", "output-area-almost-full", "output-area-full", OneTrayEmpty, "other",
    ];

    /// <summary>Nothing prints with these, even when the device calls them a warning.</summary>
    private static readonly string[] Stoppers = ["door-open", "media-jam"];

    /// <summary>The kinds of supplies, by their number in the standard.</summary>
    private static readonly string[] SupplyTypes =
    [
        "", "other", "unknown", "toner", "wasteToner", "ink", "inkCartridge", "inkRibbon", "wasteInk", "opc", "developer", "fuserOil", "solidWax",
        "ribbonWax", "wasteWax", "fuser", "coronaWire", "fuserOilWick", "cleanerUnit", "fuserCleaningPad", "transferUnit", "tonerCartridge", "fuserOiler",
    ];

    /// <returns>An unknown state when the device answers but is not a printer.</returns>
    /// <exception cref="SnmpException">There was no usable answer.</exception>
    public async Task<PrinterStatus> ReadAsync(CancellationToken cancellationToken)
    {
        var activity = await ReadColumnAsync($"{Printer}.1", cancellationToken);
        if (activity.Count == 0) return PrinterStatus.Empty(PrinterState.Unknown, clock.GetUtcNow());
        var row = activity.Keys.First();
        var more = await TryAsync(() => ReadColumnsAsync([Device, $"{Printer}.2"], cancellationToken));
        // It answers, but without these two nothing says whether it is stopped.
        if (more is null) return PrinterStatus.Empty(PrinterState.Unknown, clock.GetUtcNow());
        var device = Number(more[0], row);
        var errors = ReadErrors((more[1].GetValueOrDefault(row)?.Bytes ?? default).Span);

        var state = State(Number(activity, row), device, errors);
        // A slow device still has a state: better without its trays or its levels than not at all.
        var trays = await TryAsync(() => ReadTraysAsync(cancellationToken)) ?? [];
        var supplies = await TryAsync(() => ReadSuppliesAsync(cancellationToken)) ?? [];
        var reasons = errors.Select(e => e is "offline" or OneTrayEmpty ? e
            : e + (device == Down || (state == PrinterState.Stopped && Stoppers.Contains(e)) ? "-error" : "-warning"));
        return new(state, ConditionReader.Read(state, reasons, trays, supplies), trays, supplies, clock.GetUtcNow());
    }

    /// <summary>What the device writes about the first thing that stops it.</summary>
    public async Task<string?> ReadAlertAsync(CancellationToken cancellationToken) =>
        await ReadColumnsAsync([$"{AlertTable}.2", $"{AlertTable}.8"], cancellationToken) is [var severities, var texts]
            ? texts.Where(t => Number(severities, t.Key) == Critical).Select(t => DeviceWords.Message(t.Value.Text)).FirstOrDefault(m => m is not null)
            : null;

    public async Task<IReadOnlyList<Supply>> ReadSuppliesAsync(CancellationToken cancellationToken)
    {
        if (await ReadColumnsAsync([.. SupplyColumns.Select(n => $"{SupplyTable}.{n}")], cancellationToken) is not
            [var colorants, var classes, var types, var names, var units, var maximums, { Count: > 0 } levels]) return [];
        var colors = await ReadColumnAsync(Colorant, cancellationToken);

        SupplyKind Kind(string key) => Number(classes, key) == Receptacle ? SupplyKind.Waste : Supply.KindOf(Type(key));
        string Type(string key) => Number(types, key) is >= 0 and var t && t < SupplyTypes.Length ? SupplyTypes[t] : "other";
        // Some printers fill this table with zeros instead of saying that they do not know.
        var hasLevels = levels.Values.Any(v => v.Number > 0);
        var areBelievable = levels.Any(l => l.Value.Number > 0 && Kind(l.Key) != SupplyKind.Waste);
        return
        [
            .. levels.Select(l =>
            {
                var kind = Kind(l.Key);
                var percent = (kind == SupplyKind.Waste ? hasLevels : areBelievable) ? StandardLevels.Percent(l.Value.Number, Number(maximums, l.Key), Number(units, l.Key)) : null;
                var color = colors.GetValueOrDefault($"{l.Key.Split('.')[0]}.{Number(colorants, l.Key)}")?.Text;
                return Supply.Create(names.GetValueOrDefault(l.Key)?.Text, kind, SupplyColors.FromName(color), kind == SupplyKind.Waste ? StandardLevels.Filled(percent) : percent);
            }),
        ];
    }

    private async Task<IReadOnlyList<TrayStatus>> ReadTraysAsync(CancellationToken cancellationToken)
    {
        if (await ReadColumnsAsync([.. TrayColumns.Select(n => $"{TrayTable}.{n}")], cancellationToken) is not
            [var units, var lengths, var widths, var maximums, var levels, { Count: > 0 } states, var names]) return [];
        return
        [
            .. states.Select(s => (s.Key, State: s.Value.Number, Name: DeviceWords.Short(names.GetValueOrDefault(s.Key)?.Text ?? ""), Unit: Number(units, s.Key), Level: Number(levels, s.Key)))
                .Where(s => !s.Name.Equals("auto", StringComparison.OrdinalIgnoreCase))
                .Select(s => new TrayStatus(
                    s.Name,
                    StandardLevels.TrayState(s.State, s.Level),
                    StandardLevels.ToMicrometers(Number(widths, s.Key), s.Unit),
                    StandardLevels.ToMicrometers(Number(lengths, s.Key), s.Unit),
                    StandardLevels.Percent(s.Level, Number(maximums, s.Key)))),
        ];
    }

    /// <param name="activity">1 other, 2 unknown, 3 idle, 4 printing, 5 warming up.</param>
    /// <param name="device">2 running, 3 warning, 5 down.</param>
    private static PrinterState State(int? activity, int? device, IReadOnlyList<string> errors) => (activity, device) switch
    {
        (_, Down) => PrinterState.Stopped,
        _ when errors.Contains("offline") => PrinterState.Stopped,
        (4 or 5, _) => PrinterState.Busy,
        _ when errors.Any(Stoppers.Contains) => PrinterState.Stopped,
        (3, _) or (1, 2 or 3) => PrinterState.Ready, // "other" while running is how the standard tells that it sleeps
        _ => PrinterState.Unknown,
    };

    private static List<string> ReadErrors(ReadOnlySpan<byte> bits)
    {
        var errors = new List<string>();
        for (var i = 0; i < Math.Min(Errors.Length, bits.Length * 8); i++)
        {
            if ((bits[i / 8] & (0x80 >> (i % 8))) != 0) errors.Add(Errors[i]);
        }
        return errors;
    }

    private async Task<Column> ReadColumnAsync(string column, CancellationToken cancellationToken) =>
        (await reader.ReadColumnAsync(column, cancellationToken)).ToDictionary();

    private async Task<IReadOnlyList<Column>> ReadColumnsAsync(IReadOnlyList<string> columns, CancellationToken cancellationToken) =>
        [.. (await reader.ReadColumnsAsync(columns, cancellationToken)).Select(c => c.ToDictionary())];

    /// <returns>Null when the device stopped answering, or takes too long: what it said before is not lost.</returns>
    private static async Task<T?> TryAsync<T>(Func<Task<T>> read) where T : class
    {
        try
        {
            return await read();
        }
        catch (Exception ex) when (ex is SnmpException or OperationCanceledException)
        {
            return null;
        }
    }

    private static int? Number(Column column, string row) => column.GetValueOrDefault(row)?.Number;
}
