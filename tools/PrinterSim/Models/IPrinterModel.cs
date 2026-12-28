using PrinterApp.Ipp.Wire;
using PrinterApp.PrinterSim.Scenarios;

namespace PrinterApp.PrinterSim.Models;

/// <summary>What makes one printer different from another; the protocol is the same for all.</summary>
public interface IPrinterModel
{
    /// <summary>False for a printer that accepts sizes it does not announce.</summary>
    bool ChecksMediaSize { get; }

    TimeSpan PageTime { get; }

    /// <summary>Whether this event stops the queue.</summary>
    bool IsStoppedBy(Scenario scenario);

    /// <summary>Its attributes, without those that depend on the queue and the time. "printer-state" is there only if the event sets it.</summary>
    IppAttributes Attributes(Scenario scenario, int port);
}
