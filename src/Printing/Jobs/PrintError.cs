namespace PrinterApp.Printing.Jobs;

public enum PrintError
{
    /// <summary>The printer could not be reached: nothing was printed.</summary>
    Unreachable,

    /// <summary>It stopped answering once the print had started: pages may still come out.</summary>
    ContactLost,

    /// <summary>It is busy: trying again later may work.</summary>
    Busy,

    /// <summary>It accepts no job for now.</summary>
    NotAccepting,

    /// <summary>It asks for an authorization.</summary>
    NotAllowed,

    FormatRefused,
    SettingsRefused,

    /// <summary>Any other refusal.</summary>
    Refused,
}

public sealed class PrintException(PrintError error, Exception? inner = null) : Exception($"The print failed: {error}.", inner)
{
    public PrintError Error { get; } = error;

    /// <summary>The code of the printer, for the details and never as the message.</summary>
    public Ipp.IppStatus? Status { get; init; }

    /// <summary>Sides that were already out, when the print takes several jobs: printing all of it again would print them twice.</summary>
    public int Printed { get; init; }

    /// <summary>The settings at fault, when the printer names them.</summary>
    public IReadOnlyList<Settings.PrintSetting> Settings { get; init; } = [];
}
