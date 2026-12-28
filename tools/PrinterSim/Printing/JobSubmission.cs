using PrinterApp.Ipp;
using PrinterApp.Ipp.Wire;
using PrinterApp.PrinterSim.Jobs;

namespace PrinterApp.PrinterSim.Printing;

/// <summary>The operations that bring a job and its document.</summary>
internal sealed class JobSubmission(PrinterContext printer)
{
    public IppAnswer ValidateJob(IppMessage request)
    {
        CheckDocument(request.Operation());
        return CheckTicket(request).Answer;
    }

    public IppAnswer PrintJob(IppMessage request)
    {
        var (format, compression) = CheckDocument(request.Operation());
        var (answer, kept) = CheckTicket(request);
        var document = DocumentCompression.Expand(request.Document, compression);
        if (document.IsEmpty) throw new IppRefusal(IppStatus.BadRequest, "Print-Job needs a document.");
        var job = Create(request, kept);
        printer.Queue.Receive(job.Id, format, document);
        return answer with { Groups = [JobDescription.Status(printer, printer.Queue.Close(job.Id))] };
    }

    public IppAnswer CreateJob(IppMessage request)
    {
        var (answer, kept) = CheckTicket(request);
        return answer with { Groups = [JobDescription.Status(printer, Create(request, kept))] };
    }

    public IppAnswer SendDocument(IppMessage request)
    {
        var job = JobTarget.Find(printer.Queue, request);
        var last = request.Operation().Flag("last-document") ?? throw new IppRefusal(IppStatus.BadRequest, "last-document expected.");
        CheckIsOpen(job);
        if (!request.Document.IsEmpty)
        {
            if (!job.Document.IsEmpty) throw new IppRefusal(IppStatus.MultipleDocumentJobsNotSupported, "Only one document per job.");
            var (format, compression) = CheckDocument(request.Operation());
            job = printer.Queue.Receive(job.Id, format, DocumentCompression.Expand(request.Document, compression));
        }
        if (last) job = printer.Queue.Close(job.Id);
        return new() { Groups = [JobDescription.Status(printer, job)] };
    }

    /// <summary>PWG 5100.11: ends a job whose last document was not announced as such.</summary>
    public IppAnswer CloseJob(IppMessage request)
    {
        var job = JobTarget.Find(printer.Queue, request);
        CheckIsOpen(job);
        return new() { Groups = [JobDescription.Status(printer, printer.Queue.Close(job.Id))] };
    }

    private static void CheckIsOpen(PrintJob job)
    {
        if (job.IsClosed || job.IsFinished) throw new IppRefusal(IppStatus.NotPossible, "The job does not expect a document any more.");
    }

    private (string Format, string Compression) CheckDocument(IppAttributes operation)
    {
        var all = printer.Attributes();
        var format = operation.Text("document-format") ?? all.Text("document-format-default")!;
        if (!all.Lists("document-format-supported", format))
            throw new IppRefusal(IppStatus.DocumentFormatNotSupported, "This document format is not supported.", operation.Only("document-format"));
        var compression = operation.Text("compression") ?? "none";
        if (!all.Lists("compression-supported", compression))
            throw new IppRefusal(IppStatus.CompressionNotSupported, "This compression is not supported.", operation.Only("compression"));
        return (format, compression);
    }

    /// <summary>The check shared by Validate-Job, Print-Job and Create-Job.</summary>
    private (IppAnswer Answer, IppAttributes Kept) CheckTicket(IppMessage request)
    {
        var mustBeExact = request.Operation().Flag("ipp-attribute-fidelity") ?? false;
        var check = TicketCheck.Run(request.Group(IppTag.JobAttributes), printer.Attributes(), printer.Model.ChecksMediaSize);
        if (check.Refused.Count > 0)
        {
            if (mustBeExact) throw new IppRefusal(IppStatus.AttributesOrValuesNotSupported, "Some attributes or values are not supported.", check.Refused);
            var ignored = new IppAttributes();
            foreach (var (name, values) in check.Substituted.Concat(check.Refused)) ignored.Add(name, values);
            return (new(IppStatus.OkIgnoredOrSubstitutedAttributes) { Unsupported = ignored }, check.Kept);
        }
        if (check.Conflicting.Count == 0) return (new(), check.Kept);
        if (mustBeExact) throw new IppRefusal(IppStatus.ConflictingAttributes, "Some attributes conflict with each other.", check.Conflicting);
        return (new(IppStatus.OkConflictingAttributes) { Unsupported = check.Substituted }, check.Kept);
    }

    private PrintJob Create(IppMessage request, IppAttributes kept)
    {
        if (printer.Scenario.RefusesJobs) throw new IppRefusal(IppStatus.Busy, "The printer is busy, try again later.");
        var operation = request.Operation();
        return printer.Queue.Create(operation.Text("job-name") ?? "untitled", JobTarget.UserName(operation), kept);
    }
}
