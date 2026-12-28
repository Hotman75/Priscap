namespace PrinterApp.PrinterSim;

/// <summary>0 lets the system choose.</summary>
public sealed record SimulatorPorts(int Control, int Printer, int Hp, int Scanner)
{
    public static SimulatorPorts Usual { get; } = new(8630, 8631, 8632, 8633);

    public static SimulatorPorts Free { get; } = new(0, 0, 0, 0);
}
