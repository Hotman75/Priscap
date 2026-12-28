using System.Collections.Concurrent;
using System.Text;
using PrinterApp.Ipp.Wire;
using PrinterApp.PrinterSim.Scenarios;

namespace PrinterApp.PrinterSim.Models;

/// <summary>
/// The IPP attributes recorded on a real HP OfficeJet 5740, moved to this machine.
/// Recorded: at rest, and very low ink, which stops its queue. Assumed: empty tray, jam and busy.
/// </summary>
internal sealed class HpOfficejet5740Printer : IPrinterModel
{
    /// <summary>They depend on the queue and the time.</summary>
    private static readonly HashSet<string> Computed = ["printer-state", "queued-job-count", "printer-up-time", "printer-current-time"];

    private static readonly string[] PerUri = ["printer-uri-supported", "uri-security-supported", "uri-authentication-supported"];

    private readonly string _atRest = Recordings.ReadText("hp/ipp/printer-attributes.json");
    private readonly string _inkVeryLow = Recordings.ReadText("hp/ipp/printer-attributes.ink-very-low.json");
    private readonly ConcurrentDictionary<(Scenario, int), IppAttributes> _known = new();

    /// <summary>The real one accepts whimsical sizes.</summary>
    public bool ChecksMediaSize => false;

    public TimeSpan PageTime => TimeSpan.FromSeconds(0.4);

    public bool IsStoppedBy(Scenario scenario) =>
        scenario == Scenario.TrayEmpty || scenario == Scenario.Jam || scenario == Scenario.InkLow;

    public IppAttributes Attributes(Scenario scenario, int port) => _known.GetOrAdd((scenario, port), key => Build(key.Item1, key.Item2));

    private IppAttributes Build(Scenario scenario, int port)
    {
        var recorded = AttributeNotation.Parse(Recordings.Relocate(scenario == Scenario.InkLow ? _inkVeryLow : _atRest, port));
        // The simulator does not speak TLS: the ipps address goes, with its two parallel values.
        var kept = recorded["printer-uri-supported"].Index()
            .Where(uri => uri.Item.AsText()?.StartsWith("ipps:", StringComparison.Ordinal) == false).Select(uri => uri.Index).ToList();

        var attributes = new IppAttributes();
        foreach (var (name, values) in recorded.Where(a => !Computed.Contains(a.Name)))
            attributes.Add(name, PerUri.Contains(name) ? [.. kept.Select(i => values[i])] : values);

        if (scenario == Scenario.Busy) return attributes.Add("printer-state", IppValue.Enum(PrinterStateValue.Processing));
        if (!IsStoppedBy(scenario)) return attributes;
        attributes.Add("printer-state", IppValue.Enum(PrinterStateValue.Stopped));
        if (scenario == Scenario.Jam) AddReason(attributes, "media-jam-error");
        if (scenario == Scenario.TrayEmpty)
        {
            AddReason(attributes, "media-empty-error");
            var trays = attributes["printer-input-tray"];
            attributes.Add("printer-input-tray", [Emptied(trays[0]), .. trays.Skip(1)]);
        }
        return attributes;
    }

    private static void AddReason(IppAttributes attributes, string reason) =>
        attributes.Add("printer-state-reasons", [IppValue.Keyword(reason), .. attributes["printer-state-reasons"]]);

    private static IppValue Emptied(IppValue tray) => IppValue.FromRaw(tray.Tag, Encoding.UTF8.GetBytes(
        Encoding.UTF8.GetString(tray.Raw.Span).Replace("status=0", "status=19", StringComparison.Ordinal)));
}
