using PrinterApp.Ipp;
using PrinterApp.Ipp.Wire;

namespace PrinterApp.PrinterSim.Printing;

/// <summary>The printer refuses the request.</summary>
/// <param name="unsupported">The attributes at fault, given back to the client.</param>
internal sealed class IppRefusal(IppStatus status, string message, IppAttributes? unsupported = null) : Exception(message)
{
    public IppStatus Status { get; } = status;

    public IppAttributes Unsupported { get; } = unsupported ?? new();
}
