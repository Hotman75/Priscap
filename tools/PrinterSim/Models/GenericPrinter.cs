using PrinterApp.Ipp.Wire;
using PrinterApp.PrinterSim.Scenarios;

namespace PrinterApp.PrinterSim.Models;

/// <summary>
/// A printer after the model of IPP Everywhere (PWG 5100.14). It announces only what the simulator
/// does; "ipp-everywhere" itself is left out, as nothing has verified its conformity.
/// </summary>
internal sealed class GenericPrinter : IPrinterModel
{
    private readonly IppAttributes _fixed = AttributeNotation.Parse(Recordings.ReadText("generic/generic-printer.json"));

    public bool ChecksMediaSize => true;

    public TimeSpan PageTime => TimeSpan.FromSeconds(0.2);

    public bool IsStoppedBy(Scenario scenario) => scenario == Scenario.TrayEmpty || scenario == Scenario.Jam || scenario == Scenario.Unfamiliar;

    public IppAttributes Attributes(Scenario scenario, int port)
    {
        var attributes = new IppAttributes()
            .Add("printer-uri-supported", IppValue.Text(IppTag.Uri, $"ipp://127.0.0.1:{port}/ipp/print"))
            .Add("printer-more-info", IppValue.Text(IppTag.Uri, $"http://127.0.0.1:{port}/"));
        foreach (var (name, values) in _fixed) attributes.Add(name, values);
        attributes.Add("printer-state-reasons", IppValue.Keyword("none"));

        if (scenario == Scenario.TrayEmpty)
        {
            attributes.Add("printer-state", IppValue.Enum(PrinterStateValue.Stopped))
                .Add("printer-state-reasons", IppValue.Keyword("media-empty-error"))
                .Add("media-ready", IppValue.OutOfBand(IppTag.NoValue))
                .Add("media-col-ready", IppValue.OutOfBand(IppTag.NoValue));
        }
        else if (scenario == Scenario.Jam)
        {
            attributes.Add("printer-state", IppValue.Enum(PrinterStateValue.Stopped))
                .Add("printer-state-reasons", IppValue.Keyword("media-jam-error"));
        }
        else if (scenario == Scenario.Unfamiliar)
        {
            attributes.Add("printer-state", IppValue.Enum(PrinterStateValue.Stopped))
                .Add("printer-state-reasons", IppValue.Keyword("vendor-pad-counter-error"));
        }
        else if (scenario == Scenario.FeederMisfeed)
        {
            attributes.Add("printer-state-reasons", IppValue.Keyword("scan-media-path-input-feed-error"));
        }
        else if (scenario == Scenario.InkLow)
        {
            attributes.Add("printer-state-reasons", IppValue.Keyword("marker-supply-low-warning"))
                .Add("marker-levels", IppValue.Integer(2), IppValue.Integer(70));
        }
        else if (scenario == Scenario.Busy)
        {
            attributes.Add("printer-state", IppValue.Enum(PrinterStateValue.Processing));
        }
        var isEvent = scenario != Scenario.Normal && scenario != Scenario.Offline;
        return attributes.Add("printer-state-message", IppValue.Text(IppTag.Text, isEvent ? scenario.Description : ""));
    }
}
