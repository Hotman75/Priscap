using System.Buffers;
using PrinterApp.Ipp.Wire;

namespace PrinterApp.Ipp.Client;

/// <summary>
/// Talks to one printer. Each method sends one operation and nothing else; the only repetition is
/// the same request in IPP 1.1 when the printer refuses 2.0. A refusal by the printer is a normal
/// answer; <see cref="IppTransportException"/> means that there was no answer.
/// </summary>
public sealed class IppClient : IDisposable
{
    private static readonly IppVersion Preferred = new(2, 0), Fallback = new(1, 1);

    private readonly Uri _printer;
    private readonly IppClientOptions _options;
    private readonly IppTransport _transport;
    private int _lastRequestId;
    private volatile bool _refusesPreferred;

    /// <param name="printer">Its ipp:// or ipps:// address.</param>
    public IppClient(Uri printer, IppClientOptions? options = null)
    {
        _printer = printer;
        _options = options ?? new();
        _transport = new IppTransport(printer, _options);
    }

    /// <param name="requested">Names of attributes or of groups; everything usual when null.</param>
    /// <param name="documentFormat">Asks for the attributes that apply to this format.</param>
    public Task<IppResponse> GetPrinterAttributesAsync(
        IReadOnlyList<string>? requested = null, string? documentFormat = null, CancellationToken cancellationToken = default) =>
        SendAsync(IppOperation.GetPrinterAttributes,
            Start().AddText("document-format", IppTag.MimeMediaType, documentFormat).AddKeywords("requested-attributes", requested),
            cancellationToken);

    /// <summary>Asks whether a job would be accepted. Nothing is printed.</summary>
    public Task<IppResponse> ValidateJobAsync(IppJobTicket ticket, string? documentFormat = null, CancellationToken cancellationToken = default) =>
        SendAsync(IppOperation.ValidateJob,
            Start().AddTicket(ticket).AddText("document-format", IppTag.MimeMediaType, documentFormat),
            cancellationToken, ticket.Attributes);

    public Task<IppResponse> CreateJobAsync(IppJobTicket ticket, CancellationToken cancellationToken = default) =>
        SendAsync(IppOperation.CreateJob, Start().AddTicket(ticket), cancellationToken, ticket.Attributes);

    /// <summary>
    /// Sends the document of a job made by <see cref="CreateJobAsync"/>. If the printer turns out to
    /// refuse IPP 2.0 and the document cannot be rewound, the refusal is returned and the next call will use 1.1.
    /// </summary>
    public Task<IppResponse> SendDocumentAsync(int jobId, IppDocument document, bool last = true, CancellationToken cancellationToken = default) =>
        SendAsync(IppOperation.SendDocument,
            Start(jobId).AddDocument(document).Add("last-document", IppValue.Boolean(last)),
            cancellationToken, document: document);

    /// <summary>Creates a job and sends its document in one request. Same limit as <see cref="SendDocumentAsync"/> for IPP 1.1.</summary>
    public Task<IppResponse> PrintJobAsync(IppJobTicket ticket, IppDocument document, CancellationToken cancellationToken = default) =>
        SendAsync(IppOperation.PrintJob, Start().AddTicket(ticket).AddDocument(document), cancellationToken, ticket.Attributes, document);

    public Task<IppResponse> GetJobAttributesAsync(int jobId, IReadOnlyList<string>? requested = null, CancellationToken cancellationToken = default) =>
        SendAsync(IppOperation.GetJobAttributes, Start(jobId).AddKeywords("requested-attributes", requested), cancellationToken);

    /// <param name="which">"not-completed" (what a printer assumes when null), "completed", and so on.</param>
    public Task<IppResponse> GetJobsAsync(
        string? which = null, int? limit = null, IReadOnlyList<string>? requested = null, CancellationToken cancellationToken = default)
    {
        var attributes = Start();
        if (limit is { } maximum) attributes.Add("limit", IppValue.Integer(maximum));
        attributes.AddKeywords("requested-attributes", requested).AddText("which-jobs", IppTag.Keyword, which);
        return SendAsync(IppOperation.GetJobs, attributes, cancellationToken);
    }

    public Task<IppResponse> CancelJobAsync(int jobId, CancellationToken cancellationToken = default) =>
        SendAsync(IppOperation.CancelJob, Start(jobId), cancellationToken);

    /// <summary>Makes the printer show itself.</summary>
    /// <param name="actions">"flash", "sound", "display"; the printer chooses when null.</param>
    public Task<IppResponse> IdentifyPrinterAsync(
        IReadOnlyList<string>? actions = null, string? message = null, CancellationToken cancellationToken = default) =>
        SendAsync(IppOperation.IdentifyPrinter,
            Start().AddKeywords("identify-actions", actions).AddText("message", IppTag.Text, message), cancellationToken);

    public void Dispose() => _transport.Dispose();

    private IppAttributes Start(int? jobId = null) => IppRequestAttributes.Start(_printer, _options.UserName, jobId);

    private async Task<IppResponse> SendAsync(
        IppOperation operation, IppAttributes attributes, CancellationToken cancellationToken, IppAttributes? job = null, IppDocument? document = null)
    {
        List<IppGroup> groups = [new(IppTag.OperationAttributes, attributes)];
        if (job is { Count: > 0 }) groups.Add(new(IppTag.JobAttributes, job));
        var content = document?.Content;
        var start = content is { CanSeek: true } ? content.Position : 0;
        var version = _refusesPreferred ? Fallback : Preferred;

        var response = await ExchangeAsync(version, operation, groups, document, cancellationToken);
        if (response.Status != IppStatus.VersionNotSupported || version == Fallback) return response;

        _refusesPreferred = true;
        if (content is { CanSeek: false }) return response;
        if (content is not null) content.Position = start;
        return await ExchangeAsync(Fallback, operation, groups, document, cancellationToken);
    }

    private async Task<IppResponse> ExchangeAsync(
        IppVersion version, IppOperation operation, IReadOnlyList<IppGroup> groups, IppDocument? document, CancellationToken cancellationToken)
    {
        var id = NextRequestId();
        var head = new ArrayBufferWriter<byte>();
        IppWriter.WriteHead(new(version, (ushort)operation, id, groups), head);
        var bytes = await _transport.ExchangeAsync(head.WrittenMemory, document?.Content, document?.StallTimeout, cancellationToken);
        IppMessage answer;
        try
        {
            answer = IppReader.Read(bytes);
        }
        catch (IppFormatException ex)
        {
            throw new IppTransportException(IppTransportError.InvalidResponse, ex);
        }
        return answer.RequestId == id ? new(answer) : throw new IppTransportException(IppTransportError.WrongRequestId);
    }

    /// <summary>Numbers go from 1 to the largest integer, then start again.</summary>
    private int NextRequestId() => (Interlocked.Increment(ref _lastRequestId) & int.MaxValue) is var id and > 0 ? id : NextRequestId();
}
