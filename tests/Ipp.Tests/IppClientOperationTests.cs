using PrinterApp.Ipp.Client;
using PrinterApp.Ipp.Wire;

namespace PrinterApp.Ipp.Tests;

public class IppClientOperationTests
{
    private static readonly IppJobTicket Ticket = new()
    {
        Name = "Letter",
        Fidelity = false,
        Attributes = new IppAttributes().Add("copies", IppValue.Integer(2)),
    };

    private static CancellationToken Stop => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Nothing_is_sent_before_a_call()
    {
        using var printer = new FakePrinter(FakePrinter.Ipp(IppStatus.Ok));
        using var client = printer.Client();
        await Task.Delay(100, Stop);
        Assert.Empty(printer.Requests);
    }

    [Fact]
    public async Task Each_operation_sends_one_request_in_the_order_of_the_standard()
    {
        using var printer = new FakePrinter(FakePrinter.Ipp(IppStatus.Ok));
        using var client = printer.Client(new() { UserName = "guest" });
        var document = new IppDocument(new MemoryStream("page"u8.ToArray()), "image/urf") { Name = "Page" };

        await client.GetPrinterAttributesAsync(["printer-state", "media-col-database"], cancellationToken: Stop);
        await client.ValidateJobAsync(Ticket, "image/urf", Stop);
        await client.CreateJobAsync(Ticket, Stop);
        await client.SendDocumentAsync(7, document, cancellationToken: Stop);
        await client.PrintJobAsync(Ticket, new(new MemoryStream("page"u8.ToArray()), "image/urf"), Stop);
        await client.GetJobAttributesAsync(7, ["job-state"], Stop);
        await client.GetJobsAsync("completed", 5, cancellationToken: Stop);
        await client.CancelJobAsync(7, Stop);
        await client.IdentifyPrinterAsync(["flash"], cancellationToken: Stop);

        var messages = printer.Requests.Select(r => r.Message).ToList();
        IppOperation[] expected =
        [
            IppOperation.GetPrinterAttributes, IppOperation.ValidateJob, IppOperation.CreateJob, IppOperation.SendDocument,
            IppOperation.PrintJob, IppOperation.GetJobAttributes, IppOperation.GetJobs, IppOperation.CancelJob, IppOperation.IdentifyPrinter,
        ];
        Assert.Equal(expected, messages.Select(m => (IppOperation)m.Code));
        Assert.Equal(messages.Count, messages.Select(m => m.RequestId).Distinct().Count());
        foreach (var operation in messages.Select(m => m.Group(IppTag.OperationAttributes)))
        {
            Assert.Equal(["attributes-charset", "attributes-natural-language", "printer-uri"], operation.Take(3).Select(a => a.Name));
            Assert.Equal(printer.Uri.AbsoluteUri, operation["printer-uri"][0].AsText());
            Assert.Equal("guest", operation["requesting-user-name"][0].AsText());
        }
        Assert.Equal(2, messages[1].Group(IppTag.JobAttributes)["copies"][0].AsInteger());
        Assert.Equal("page", System.Text.Encoding.ASCII.GetString(messages[3].Document.Span));
        Assert.Equal(7, messages[3].Group(IppTag.OperationAttributes)["job-id"][0].AsInteger());
        Assert.True(messages[3].Group(IppTag.OperationAttributes)["last-document"][0].AsBoolean());
        Assert.Equal("image/urf", messages[4].Group(IppTag.OperationAttributes)["document-format"][0].AsText());
        Assert.Equal("completed", messages[6].Group(IppTag.OperationAttributes)["which-jobs"][0].AsText());
        Assert.Equal("flash", messages[8].Group(IppTag.OperationAttributes)["identify-actions"][0].AsText());
    }

    [Theory]
    [InlineData(IppStatus.OkIgnoredOrSubstitutedAttributes, true)]
    [InlineData(IppStatus.OkConflictingAttributes, true)]
    [InlineData(IppStatus.AttributesOrValuesNotSupported, false)]
    public async Task What_the_printer_ignored_is_shown_even_after_a_success(IppStatus status, bool success)
    {
        var ignored = new IppGroup(IppTag.UnsupportedAttributes, new IppAttributes().Add("print-quality", IppValue.Enum(5)));
        using var printer = new FakePrinter(FakePrinter.Ipp(status, ignored));
        using var client = printer.Client();
        var response = await client.ValidateJobAsync(Ticket, cancellationToken: Stop);
        Assert.Equal((status, success), (response.Status, response.IsSuccess));
        Assert.Equal(5, response.Unsupported["print-quality"][0].AsInteger());
    }

    [Fact]
    public async Task Falls_back_to_the_older_version_once_and_remembers_it()
    {
        using var printer = new FakePrinter(OnlyVersion1);
        using var client = printer.Client();
        var content = new MemoryStream("skipped page"u8.ToArray()) { Position = 8 };
        Assert.True((await client.PrintJobAsync(Ticket, new(content, "image/urf"), Stop)).IsSuccess);
        Assert.True((await client.GetPrinterAttributesAsync(cancellationToken: Stop)).IsSuccess);
        var messages = printer.Requests.Select(r => r.Message).ToList();
        Assert.Equal([2, 1, 1], messages.Select(m => (int)m.Version.Major));
        Assert.Equal("page"u8.ToArray(), messages[1].Document.ToArray());
    }

    [Fact]
    public async Task A_document_that_cannot_be_rewound_is_never_sent_twice()
    {
        using var printer = new FakePrinter(OnlyVersion1);
        using var client = printer.Client();
        var refused = await client.SendDocumentAsync(1, new(new ForwardStream("page"u8.ToArray()), "image/urf"), cancellationToken: Stop);
        Assert.Equal(IppStatus.VersionNotSupported, refused.Status);
        Assert.Single(printer.Requests);
        Assert.True((await client.SendDocumentAsync(1, new(new ForwardStream("page"u8.ToArray()), "image/urf"), cancellationToken: Stop)).IsSuccess);
    }

    [Fact]
    public async Task The_length_is_announced_when_known_and_chunks_are_used_otherwise()
    {
        using var printer = new FakePrinter(FakePrinter.Ipp(IppStatus.Ok));
        using var client = printer.Client();
        var bytes = new byte[300_000];
        new Random(1).NextBytes(bytes);
        await client.SendDocumentAsync(1, new(new MemoryStream(bytes), "image/urf"), cancellationToken: Stop);
        await client.SendDocumentAsync(1, new(new ForwardStream(bytes), "image/urf"), cancellationToken: Stop);
        var requests = printer.Requests.ToList();
        Assert.Contains("Content-Length:", requests[0].Head, StringComparison.Ordinal);
        Assert.Contains("Transfer-Encoding: chunked", requests[1].Head, StringComparison.Ordinal);
        Assert.All(requests, r => Assert.Equal(bytes, r.Message.Document.ToArray()));
        Assert.All(requests, r => Assert.DoesNotContain("Expect:", r.Head, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Agreement_is_asked_for_documents_only_and_on_demand()
    {
        using var printer = new FakePrinter(FakePrinter.Ipp(IppStatus.Ok));
        using var client = printer.Client(new() { ExpectContinue = true });
        await client.GetPrinterAttributesAsync(cancellationToken: Stop);
        await client.SendDocumentAsync(1, new(new MemoryStream([1]), "image/urf"), cancellationToken: Stop);
        Assert.Equal([false, true], printer.Requests.Select(r => r.Head.Contains("Expect: 100-continue", StringComparison.Ordinal)));
    }

    private static byte[] OnlyVersion1(ReceivedRequest request) =>
        FakePrinter.Ipp(request.Message.Version.Major == 1 ? IppStatus.Ok : IppStatus.VersionNotSupported)(request);
}
