using System.Diagnostics;
using System.Net;
using System.Text.RegularExpressions;
using PrinterApp.Ipp.Client;

namespace PrinterApp.Scanning.Escl;

/// <summary>Starts a scan, and says clearly why it could not.</summary>
internal sealed partial class EsclStarter(EsclTransport transport, ScanTiming timing)
{
    private readonly UnansweredStart _unanswered = new(transport, timing);

    /// <returns>The identifier of the scan.</returns>
    public async Task<string> StartAsync(ScanTicket ticket, CancellationToken cancellationToken)
    {
        var settings = EsclSettingsWriter.Write(ticket);
        var start = Stopwatch.GetTimestamp();
        var before = await StatusBeforeAsync(cancellationToken);
        while (true)
        {
            using var response = await AskOrExplainAsync(settings, before, ticket.Settings.Source, cancellationToken);
            if (JobOf(response) is { } job) return job;
            if (response.IsSuccessStatusCode) throw Refused(ScanError.Failed, response);

            var status = await StatusAsync(cancellationToken);
            before = status;
            if (ticket.Settings.Source != ScanSource.Glass && status is not null)
            {
                if (status.FeederProblem() is { } problem) throw problem;
                if (status.Scanner.Feeder == FeederState.Empty) throw status.Because(ScanError.FeederEmpty);
            }
            // Some scanners say "conflict" for a scan already running.
            var isBusy = response.StatusCode == HttpStatusCode.ServiceUnavailable
                || response.StatusCode == HttpStatusCode.Conflict && status?.Scanner.State == ScannerState.Busy;
            if (!isBusy) throw Refused(Meaning(response.StatusCode), response);
            // Nothing was started: asking again cannot scan twice.
            var pause = RetryDelay.Of(response, timing);
            if (Stopwatch.GetElapsedTime(start) + pause > timing.WhileBusy) throw Refused(ScanError.Busy, response);
            await Task.Delay(pause, cancellationToken);
        }
    }

    /// <summary>Nothing that could lead to another page of the device.</summary>
    [GeneratedRegex(@"\A[A-Za-z0-9._~:-]{1,200}\z")]
    private static partial Regex Identifier();

    private static ScanError Meaning(HttpStatusCode status) => status switch
    {
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => ScanError.NotAllowed,
        HttpStatusCode.BadRequest or HttpStatusCode.Conflict => ScanError.SettingsRefused,
        _ => ScanError.Failed,
    };

    private static ScanException Refused(ScanError error, HttpResponseMessage response) => new(error) { Code = $"HTTP {(int)response.StatusCode}" };

    private static ScanException Unanswered(HttpRequestException ex) => new(DeviceHttp.RefusedCertificate(ex) is not null ? ScanError.CertificateRefused
        : EsclTransport.IsOutOfReach(ex) ? ScanError.Unreachable : ScanError.ContactLost, ex);

    /// <summary>Only the identifier is kept: the host that a scanner gives may be one it had on another network.</summary>
    private static string? JobOf(HttpResponseMessage response)
    {
        if (response.StatusCode != HttpStatusCode.Created || response.Headers.Location is not { } location) return null;
        var path = location.IsAbsoluteUri ? location.AbsolutePath : location.OriginalString.Split('?', '#')[0];
        return EsclStatus.JobId(path) is var id && IsIdentifier(id) ? id : null;
    }

    internal static bool IsIdentifier(string id) => Identifier().IsMatch(id) && id is not ("." or "..");

    /// <summary>
    /// A feeder that does not catch its sheet may leave the request without any answer, while the scanner still tells its state.
    /// </summary>
    private async Task<HttpResponseMessage> AskOrExplainAsync(byte[] settings, EsclStatus? before, ScanSource source, CancellationToken cancellationToken)
    {
        var asked = Stopwatch.GetTimestamp();
        try
        {
            return await AskAsync(settings, before, asked, cancellationToken);
        }
        catch (ScanException ex) when (ex.Error == ScanError.ContactLost)
        {
            var explanation = await _unanswered.ExplainAsync(before, asked, source, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (explanation is null) throw;
            throw explanation;
        }
    }

    /// <summary>Only to recognize later what this request started: not worth a long wait.</summary>
    private async Task<EsclStatus?> StatusBeforeAsync(CancellationToken cancellationToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timing.Connect);
        try
        {
            return await transport.ReadStatusAsync(deadline.Token, isLast: true);
        }
        catch (HttpRequestException ex)
        {
            throw Unanswered(ex);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return null;
        }
    }

    private async Task<HttpResponseMessage> AskAsync(byte[] settings, EsclStatus? before, long asked, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var asking = transport.CreateAsync(settings, CancellationToken.None);
        try
        {
            return await asking.WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // A slow answer is still awaited, but not by the user.
            var stopping = StopWhatStartsAsync(asking);
            await Task.WhenAny(stopping, Task.Delay(timing.Stop, CancellationToken.None));
            if (!stopping.IsCompleted || !await stopping) await _unanswered.StopAsync(before, asked);
            throw;
        }
        catch (HttpRequestException ex)
        {
            throw Unanswered(ex);
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException)
        {
            throw new ScanException(ScanError.ContactLost, ex);
        }
    }

    /// <summary>The scanner may have been starting when the user canceled: its answer is needed to stop it.</summary>
    /// <returns>False when it is still not known whether something started.</returns>
    private async Task<bool> StopWhatStartsAsync(Task<HttpResponseMessage> asking)
    {
        try
        {
            using var response = await asking;
            if (JobOf(response) is { } job) await transport.StopAsync(job);
            return true;
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException or HttpRequestException or ObjectDisposedException)
        {
            return ex is HttpRequestException failure && EsclTransport.IsOutOfReach(failure);
        }
    }

    private async Task<EsclStatus?> StatusAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await transport.ReadStatusAsync(cancellationToken);
        }
        catch (HttpRequestException)
        {
            return null;
        }
    }
}
