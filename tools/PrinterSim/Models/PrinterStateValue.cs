namespace PrinterApp.PrinterSim.Models;

/// <summary>Values of "printer-state" (RFC 8011, section 5.4.11).</summary>
internal static class PrinterStateValue
{
    public const int Idle = 3, Processing = 4, Stopped = 5;
}
