using PrinterApp.Ipp;
using PrinterApp.Ipp.Wire;

namespace PrinterApp.PrinterSim.Printing;

/// <summary>What an operation answers when it is not refused.</summary>
internal sealed record IppAnswer(IppStatus Status = IppStatus.Ok)
{
    public IppAttributes Unsupported { get; init; } = new();

    public IReadOnlyList<IppGroup> Groups { get; init; } = [];
}
