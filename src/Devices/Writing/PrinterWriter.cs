using System.Net.Http.Headers;
using PrinterApp.Devices.Hp;
using PrinterApp.Discovery;
using PrinterApp.Discovery.Probing;
using PrinterApp.Ipp.Client;

namespace PrinterApp.Devices.Writing;

/// <summary>
/// The only place that changes something in a printer. It reads the page before, sends one of the known forms
/// if the printer offers it, reads the page again, and writes down what happened.
/// </summary>
/// <param name="host">A name or an address; an IPv6 address is in brackets.</param>
/// <param name="note">Told of each write that was sent or refused, in words that hold nothing private.</param>
/// <param name="sent">Told of each write just before it leaves, as <see cref="WriteOutcome.Unverified"/>, then of what came of it; never of one that was not tried.</param>
internal sealed class PrinterWriter(string host, IReadOnlyList<DiscoveredService> services, ProbeOptions options, Action<string> note, Action<PrinterWrite, WriteOutcome>? sent = null)
{
    /// <summary>The printer answers before its own page follows.</summary>
    private const int Readings = 4;

    private static readonly TimeSpan BetweenReadings = TimeSpan.FromMilliseconds(500);

    private readonly HpPageReader _reader = new(host, services, options);

    /// <summary>Sends it once at most. Can only be cancelled before: what was sent is always checked.</summary>
    public async Task<WriteOutcome> SendAsync(PrinterWrite write, CancellationToken cancellationToken)
    {
        var outcome = await RunAsync(write, cancellationToken);
        note($"Printer write: {write.Name}: {outcome}");
        return outcome;
    }

    private async Task<WriteOutcome> RunAsync(PrinterWrite write, CancellationToken cancellationToken)
    {
        if (ForbiddenWrites.Concerns(write.Path, write.Body)) return WriteOutcome.NotOffered;
        var answer = await _reader.ReadAsync(write.Path, cancellationToken);
        if (answer.Page is not { } before) return answer.HasAnswered ? WriteOutcome.NotOffered : WriteOutcome.NoAnswer;
        if (!write.IsOffered(before)) return WriteOutcome.NotOffered;

        note($"Printer write: {write.Name}: sending");
        sent?.Invoke(write, WriteOutcome.Unverified);
        // What the printer says to it proves little, and may be lost: only its page tells.
        note($"Printer write: {write.Name}: {await PutAsync(write, answer.Port)}");
        var outcome = await CheckAsync(write, before);
        sent?.Invoke(write, outcome);
        return outcome;
    }

    private async Task<WriteOutcome> CheckAsync(PrinterWrite write, ReadOnlyMemory<byte> before)
    {
        var outcome = WriteOutcome.Unverified;
        for (var i = 0; i < Readings; i++)
        {
            if (i > 0) await Task.Delay(BetweenReadings, CancellationToken.None);
            if ((await _reader.ReadAsync(write.Path, CancellationToken.None)).Page is not { } after || !write.IsAbout(after)) continue;
            var isTaken = !write.IsOffered(after);
            if (isTaken && write.LeavesTheRest(before, after)) return WriteOutcome.Done;
            // Read while the printer still changes, the page may hold a passing value: only the last reading counts.
            if (isTaken) note($"Printer write: {write.Name}: different now: {string.Join(", ", HpXml.DifferentNames(before, after))}");
            outcome = isTaken ? WriteOutcome.DoneWithOtherChanges : WriteOutcome.NotTaken;
        }
        return outcome;
    }

    /// <returns>What was answered, for the journal.</returns>
    private async Task<string> PutAsync(PrinterWrite write, int port)
    {
        using var deadline = new CancellationTokenSource(options.AnswerTimeout);
        using var client = new HttpClient(new DeviceHttp(options.ConnectTimeout, options.AcceptCertificate).CreateHandler(host)) { Timeout = Timeout.InfiniteTimeSpan };
        using var request = new HttpRequestMessage(HttpMethod.Put, new Uri($"http://{host}:{port}{write.Path}")) { Content = new ReadOnlyMemoryContent(write.Body) };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("text/xml");
        try
        {
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
            return $"answered {(int)response.StatusCode}";
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or IppTransportException or OperationCanceledException)
        {
            return "no answer";
        }
    }
}
