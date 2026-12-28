namespace PrinterApp.Printing.Jobs;

public sealed record PrintTiming
{
    public TimeSpan BetweenReadings { get; init; } = TimeSpan.FromSeconds(1);

    /// <summary>How long a printer may stay silent before the app gives up following it. Some of them sleep or restart their network.</summary>
    public TimeSpan LongestSilence { get; init; } = TimeSpan.FromSeconds(60);

    /// <summary>
    /// How long a document may stop leaving when the printer says nothing of the job. A printer out of paper takes nothing more
    /// until somebody comes. There is no limit as long as it answers.
    /// </summary>
    public TimeSpan LongestStall { get; init; } = TimeSpan.FromMinutes(30);

    /// <summary>How long a printer may stop by itself before the user is told. Some do between two sides, for ten to twenty seconds, then go on.</summary>
    public TimeSpan BriefStop { get; init; } = TimeSpan.FromSeconds(20);

    /// <summary>How long to wait for the end of a canceled job.</summary>
    public TimeSpan AfterCancel { get; init; } = TimeSpan.FromSeconds(20);

    /// <summary>How long to wait for the number of a job canceled while the printer was taking it: it is needed to stop it.</summary>
    public TimeSpan ForNumber { get; init; } = TimeSpan.FromSeconds(8);
}
