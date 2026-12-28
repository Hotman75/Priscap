using PrinterApp.Ipp.Wire;
using PrinterApp.PrinterSim.Jobs;
using PrinterApp.PrinterSim.Models;
using PrinterApp.PrinterSim.Scenarios;

namespace PrinterApp.PrinterSim.Printing;

/// <summary>The printer as the operations see it: its model, its queue, and what happens to it now.</summary>
internal sealed class PrinterContext(IPrinterModel model, PrintQueue queue, Func<Scenario> scenario, Func<int> port)
{
    public IPrinterModel Model => model;

    public PrintQueue Queue => queue;

    public Scenario Scenario => scenario();

    public string Uri => $"ipp://127.0.0.1:{port()}{IppEndpoint.Path}";

    /// <summary>All its attributes at this moment.</summary>
    public IppAttributes Attributes()
    {
        var jobs = queue.Jobs;
        var attributes = new IppAttributes();
        foreach (var (name, values) in model.Attributes(Scenario, port())) attributes.Add(name, values);
        if (!attributes.Contains("printer-state"))
        {
            var isPrinting = jobs.Any(j => j.State == JobState.Processing);
            attributes.Add("printer-state", IppValue.Enum(isPrinting ? PrinterStateValue.Processing : PrinterStateValue.Idle));
        }
        if (!attributes.Contains("multiple-operation-time-out"))
            attributes.Add("multiple-operation-time-out", IppValue.Integer(Math.Max(1, (int)queue.OpenJobLimit.TotalSeconds)));
        return attributes
            .Add("queued-job-count", IppValue.Integer(jobs.Count(j => !j.IsFinished)))
            .Add("printer-up-time", IppValue.Integer(queue.UpTime))
            .Add("printer-current-time", AttributeNotation.Date(DateTime.UtcNow));
    }
}
