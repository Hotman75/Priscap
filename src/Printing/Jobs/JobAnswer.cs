namespace PrinterApp.Printing.Jobs;

/// <summary>What came back from one question about a job.</summary>
/// <param name="Reading">Null when nothing was learned: worth asking again.</param>
/// <param name="Failure">Why there was no answer at all. Null when the printer answered something.</param>
internal sealed record JobAnswer(JobReading? Reading, Exception? Failure = null)
{
    public bool HasContact => Failure is null;
}
