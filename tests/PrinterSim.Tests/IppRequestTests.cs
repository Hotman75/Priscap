using System.Net;
using PrinterApp.Ipp;
using PrinterApp.Ipp.Wire;

namespace PrinterApp.PrinterSim.Tests;

/// <summary>What the printer checks before it does anything (RFC 8011).</summary>
public sealed class IppRequestTests : SimulatorTest
{
    private static readonly IppAttributes Exact = IppTestClient.Pwg.With("ipp-attribute-fidelity", IppValue.Boolean(true));

    [Fact]
    public async Task A_wrong_envelope_is_refused()
    {
        var client = Client("printer");
        (IppStatus, Envelope)[] cases =
        [
            (IppStatus.VersionNotSupported, new() { Version = new(9, 9) }),
            (IppStatus.BadRequest, new() { HasLanguage = false }),
            (IppStatus.BadRequest, new() { HasTarget = false }),
            (IppStatus.CharsetNotSupported, new() { Charset = "utf-16" }),
        ];
        foreach (var (status, envelope) in cases)
            Assert.Equal(status, (await client.SendAsync(IppOperation.GetPrinterAttributes, envelope: envelope)).Status());
        Assert.Equal(IppStatus.OperationNotSupported, (await client.SendAsync((IppOperation)0x0012)).Status());
    }

    [Fact]
    public async Task Something_else_than_IPP_is_refused()
    {
        var client = Client("printer");
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await Http.GetAsync(new Uri(Simulator.Printer.Address, "ipp/print"), Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, (await client.PostAsync(new byte[20], "text/plain")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("abc"u8.ToArray(), "application/ipp")).StatusCode);

        var truncated = await client.PostAsync(new byte[] { 2, 0, 0, 0x0B, 0, 0, 0, 1, 1, 0x47, 0 }, "application/ipp");
        Assert.Equal(HttpStatusCode.OK, truncated.StatusCode);
        Assert.Equal(IppStatus.BadRequest, IppReader.Read(await truncated.Content.ReadAsByteArrayAsync(Cancel)).Status());
    }

    [Fact]
    public async Task Only_the_requested_attributes_are_given()
    {
        var client = Client("printer");
        var answer = await client.SendAsync(IppOperation.GetPrinterAttributes, IppTestClient.Keywords("requested-attributes", "printer-state", "invented"));
        Assert.Equal(IppStatus.OkIgnoredOrSubstitutedAttributes, answer.Status());
        Assert.Equal(["printer-state"], answer.Group(IppTag.PrinterAttributes).Names());
        Assert.Equal(["invented"], answer.Unsupported().Texts("requested-attributes"));

        Assert.DoesNotContain("media-col-database", (await client.PrinterAsync()).Names());
        Assert.Equal(["media-col-database"], (await client.PrinterAsync("media-col-database")).Names());
        var template = await client.PrinterAsync("job-template");
        Assert.Contains("sides-supported", template.Names());
        Assert.DoesNotContain("printer-state", template.Names());
    }

    [Fact]
    public async Task Every_operation_the_generic_printer_announces_is_served()
    {
        var client = Client("printer");
        foreach (var operation in (await client.PrinterAsync())["operations-supported"].Select(v => (IppOperation)v.AsInteger()!))
            Assert.NotEqual(IppStatus.OperationNotSupported, (await client.SendAsync(operation)).Status());
    }

    [Theory]
    [InlineData("printer")]
    [InlineData("hp")]
    public async Task Validate_job_tells_what_the_printer_would_refuse(string device)
    {
        var client = Client(device);
        var good = IppTestClient.Keywords("sides", "two-sided-long-edge").With("media", IppValue.Keyword("iso_a4_210x297mm"))
            .With("printer-resolution", IppValue.Resolution(600, 600, true)).With("print-quality", IppValue.Enum(5));
        var answer = await client.SendAsync(IppOperation.ValidateJob, IppTestClient.Pwg, good);
        Assert.Equal((IppStatus.Ok, 0), (answer.Status(), answer.Unsupported().Count));

        answer = await client.SendAsync(IppOperation.ValidateJob, IppTestClient.Format("application/pdf"));
        Assert.Equal(IppStatus.DocumentFormatNotSupported, answer.Status());
        Assert.Equal(["application/pdf"], answer.Unsupported().Texts("document-format"));

        answer = await client.SendAsync(IppOperation.ValidateJob, IppTestClient.Pwg, IppTestClient.Keywords("print-color-mode", "bi-level"));
        Assert.Equal(IppStatus.OkIgnoredOrSubstitutedAttributes, answer.Status());
        Assert.Equal(["bi-level"], answer.Unsupported().Texts("print-color-mode"));

        answer = await client.SendAsync(IppOperation.ValidateJob, IppTestClient.Pwg, IppTestClient.Keywords("invented", "x"));
        Assert.Equal(IppTag.Unsupported, Assert.Single(answer.Unsupported()["invented"]).Tag);
    }

    [Theory]
    [InlineData("printer")]
    [InlineData("hp")]
    public async Task The_members_of_media_col_are_checked_one_by_one(string device)
    {
        var client = Client(device);
        var size = new IppAttributes().Add("x-dimension", IppValue.Integer(21000)).Add("y-dimension", IppValue.Integer(29700));
        var good = IppTestClient.Keywords("media-type", "stationery").With("media-size", IppValue.Collection(size)).With("media-source", IppValue.Keyword("main"));
        Assert.Equal(IppStatus.Ok, (await Validate(good)).Status());

        var answer = await Validate(IppTestClient.Keywords("media-type", "invented").With("media-source", IppValue.Keyword("main")));
        Assert.Equal(IppStatus.OkIgnoredOrSubstitutedAttributes, answer.Status());
        Assert.Equal(["media-type"], Assert.Single(answer.Unsupported()["media-col"]).Members!.Names());

        Task<IppMessage> Validate(IppAttributes members) =>
            client.SendAsync(IppOperation.ValidateJob, IppTestClient.Pwg, new IppAttributes().Add("media-col", IppValue.Collection(members)));
    }

    [Fact]
    public async Task Fidelity_turns_a_warning_into_a_refusal()
    {
        var client = Client("printer");
        var wrong = IppTestClient.Keywords("invented", "x").With("copies", IppValue.Integer(500));

        var answer = await client.SendAsync(IppOperation.ValidateJob, IppTestClient.Pwg, wrong);
        Assert.Equal(IppStatus.OkIgnoredOrSubstitutedAttributes, answer.Status());
        Assert.Equal(["500"], answer.Unsupported().Texts("copies"));
        Assert.Equal(["<unsupported>"], answer.Unsupported().Texts("invented"));

        answer = await client.SendAsync(IppOperation.PrintJob, Exact, wrong, TestPages.Small);
        Assert.Equal(IppStatus.AttributesOrValuesNotSupported, answer.Status());
        Assert.Equal(2, answer.Unsupported().Count);
        Assert.Empty(answer.GroupsOf(IppTag.JobAttributes));
        Assert.Empty(Simulator.Printer.PrintQueue!.Jobs);
    }

    [Fact]
    public async Task The_HP_reports_that_it_cannot_print_A5_on_both_sides()
    {
        var both = IppTestClient.Keywords("media", "iso_a5_148x210mm").With("sides", IppValue.Keyword("two-sided-long-edge"));
        var answer = await Client("hp").SendAsync(IppOperation.ValidateJob, IppTestClient.Pwg, both);
        Assert.Equal(IppStatus.OkConflictingAttributes, answer.Status());
        Assert.Equal(["sides"], answer.Unsupported().Names());

        answer = await Client("hp").SendAsync(IppOperation.ValidateJob, Exact, both);
        Assert.Equal(IppStatus.ConflictingAttributes, answer.Status());
        Assert.Equal(["media", "sides"], answer.Unsupported().Names().Order());
    }

    [Fact]
    public async Task Compression_is_checked()
    {
        var client = Client("printer");
        var gzip = await client.SendAsync(IppOperation.PrintJob, IppTestClient.Pwg.With("compression", IppValue.Keyword("gzip")), document: [1, 2, 3]);
        Assert.Equal(IppStatus.CompressionError, gzip.Status());
        var lzma = await client.SendAsync(IppOperation.PrintJob, IppTestClient.Pwg.With("compression", IppValue.Keyword("lzma")), document: TestPages.Small);
        Assert.Equal(IppStatus.CompressionNotSupported, lzma.Status());
    }
}
