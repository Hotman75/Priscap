using PrinterApp.Ipp;
using PrinterApp.Ipp.Wire;
using PrinterApp.PrinterSim.Http;

namespace PrinterApp.PrinterSim.Printing;

/// <summary>IPP over HTTP: checks the envelope of a request and hands it to its operation.</summary>
internal sealed class IppEndpoint
{
    public const string Path = "/ipp/print";
    private const string MimeType = "application/ipp";
    private static readonly IppVersion Newest = new(2, 0);

    private readonly PrinterContext _printer;
    private readonly Dictionary<IppOperation, Func<IppMessage, IppAnswer>> _operations;
    private readonly Lock _oneAtATime = new();

    public IppEndpoint(PrinterContext printer, PrinterOperations printers, JobSubmission submission, JobTracking tracking)
    {
        _printer = printer;
        _operations = new()
        {
            [IppOperation.PrintJob] = submission.PrintJob,
            [IppOperation.ValidateJob] = submission.ValidateJob,
            [IppOperation.CreateJob] = submission.CreateJob,
            [IppOperation.SendDocument] = submission.SendDocument,
            [IppOperation.CloseJob] = submission.CloseJob,
            [IppOperation.CancelJob] = tracking.CancelJob,
            [IppOperation.CancelMyJobs] = tracking.CancelMyJobs,
            [IppOperation.GetJobAttributes] = tracking.GetJobAttributes,
            [IppOperation.GetJobs] = tracking.GetJobs,
            [IppOperation.GetPrinterAttributes] = printers.GetPrinterAttributes,
            [IppOperation.IdentifyPrinter] = printers.IdentifyPrinter,
        };
    }

    public HttpResponse Answer(HttpRequest request)
    {
        if (request.Method != "POST") return HttpResponse.MethodNotAllowed("POST");
        if (!request.Header("Content-Type").Split(';')[0].Trim().Equals(MimeType, StringComparison.OrdinalIgnoreCase))
            return HttpResponse.Text(415, $"{MimeType} expected.");
        IppVersion version;
        int requestId;
        try
        {
            (version, _, requestId) = IppReader.ReadHeader(request.Body.Span);
        }
        catch (IppFormatException)
        {
            return HttpResponse.Text(400, "This is not IPP.");
        }
        var isKnown = _printer.Attributes().Lists("ipp-versions-supported", version.ToString());
        IppAnswer answer;
        string? message = null;
        try
        {
            if (!isKnown) throw new IppRefusal(IppStatus.VersionNotSupported, "This version of IPP is not supported.");
            answer = Execute(IppReader.Read(request.Body));
        }
        catch (IppFormatException ex)
        {
            (answer, message) = (new(IppStatus.BadRequest), ex.Message);
        }
        catch (IppRefusal ex)
        {
            (answer, message) = (new(ex.Status) { Unsupported = ex.Unsupported }, ex.Message);
        }
        return HttpResponse.Content(MimeType, IppWriter.Write(new(isKnown ? version : Newest, (ushort)answer.Status, requestId, Groups(answer, message))));
    }

    private static List<IppGroup> Groups(IppAnswer answer, string? message)
    {
        var operation = new IppAttributes()
            .Add("attributes-charset", IppValue.Text(IppTag.Charset, "utf-8"))
            .Add("attributes-natural-language", IppValue.Text(IppTag.NaturalLanguage, "en"));
        if (message is not null) operation.Add("status-message", IppValue.Text(IppTag.Text, message));
        List<IppGroup> groups = [new(IppTag.OperationAttributes, operation)];
        if (answer.Unsupported.Count > 0) groups.Add(new(IppTag.UnsupportedAttributes, answer.Unsupported));
        return [.. groups, .. answer.Groups];
    }

    private IppAnswer Execute(IppMessage request)
    {
        CheckEnvelope(request);
        if (!_operations.TryGetValue((IppOperation)request.Code, out var operation))
            throw new IppRefusal(IppStatus.OperationNotSupported, "This operation is not supported.");
        lock (_oneAtATime) return operation(request);
    }

    /// <summary>RFC 8011, sections 4.1.2 to 4.1.5.</summary>
    private void CheckEnvelope(IppMessage request)
    {
        if (request.RequestId == 0) throw new IppRefusal(IppStatus.BadRequest, "The request-id is zero.");
        if (request.Groups is not [{ Tag: IppTag.OperationAttributes, Attributes: var operation }, ..])
            throw new IppRefusal(IppStatus.BadRequest, "The operation attributes must come first.");
        if (!operation.Take(2).Select(a => a.Name).SequenceEqual(["attributes-charset", "attributes-natural-language"]))
            throw new IppRefusal(IppStatus.BadRequest, "attributes-charset, then attributes-natural-language must come first.");
        if (!_printer.Attributes().Lists("charset-supported", operation.Text("attributes-charset")!.ToLowerInvariant()))
            throw new IppRefusal(IppStatus.CharsetNotSupported, "This charset is not supported.");
        if (!operation.Contains("printer-uri") && !operation.Contains("job-uri"))
            throw new IppRefusal(IppStatus.BadRequest, "printer-uri or job-uri expected.");
    }
}
