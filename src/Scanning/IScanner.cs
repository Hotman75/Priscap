namespace PrinterApp.Scanning;

/// <summary>One way to reach a scanner.</summary>
public interface IScanner : IDisposable
{
    /// <returns>Null when the scanner does not answer.</returns>
    Task<ScannerReading?> ReadStateAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Scans, and gives each page as soon as it is read. Leaving the enumeration, or canceling it, stops the scanner.
    /// Pages already given are complete, even when the scan ends with an error.
    /// </summary>
    /// <exception cref="ScanException">The scan did not start, or stopped before its end.</exception>
    IAsyncEnumerable<ScannedPage> ScanAsync(ScanTicket ticket, CancellationToken cancellationToken);
}
