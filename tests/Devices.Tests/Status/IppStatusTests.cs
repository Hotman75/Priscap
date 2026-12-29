using PrinterApp.Devices.Status;
using PrinterApp.Ipp.Wire;

namespace PrinterApp.Devices.Tests.Status;

/// <summary>What printers say in other ways than the simulated ones, and what they say wrongly.</summary>
public sealed class IppStatusTests
{
    [Fact]
    public void Supplies_are_read_in_the_newer_form_too()
    {
        var status = Read(Printer(3)
            .Add("printer-supply", Bytes("type=toner;maxcapacity=100;level=42;unit=percent;colorantname=cyan;"), Bytes("type=wasteToner;maxcapacity=100;level=0;unit=percent;"))
            .Add("printer-supply-description", Text("Cyan Toner"), Text("Waste")));

        Assert.Equal([("Cyan Toner", 42, SupplyState.Good), ("Waste", 100, SupplyState.Empty)], status.Supplies.Select(s => (s.Name, s.Percent!.Value, s.State)));
        Assert.Equal(["#00FFFF"], status.Supplies[0].Colors);
    }

    [Fact]
    public void An_error_about_paper_with_paper_elsewhere_is_only_a_possibility()
    {
        var status = Read(Printer(5, "media-empty-error").Add("printer-input-tray", Bytes("status=19;name=Main"), Bytes("status=0;name=Bypass")));

        var paper = Assert.Single(status.Conditions);
        Assert.Equal((ConditionSeverity.Blocking, false), (paper.Severity, paper.IsCertain));
        Assert.Equal([0], paper.Subjects);
    }

    [Fact]
    public void Photo_paper_does_not_replace_the_ordinary_paper_that_is_missing()
    {
        const string photo = "dimunit=micrometers;mediafeed=150000;mediaxfeed=100000;status=0;name=Photo";
        const string main = "dimunit=micrometers;mediafeed=297000;mediaxfeed=210000;status=19;name=Main";
        var paper = Assert.Single(Read(Printer(5, "media-empty-error").Add("printer-input-tray", Bytes(main), Bytes(photo))).Conditions);

        Assert.Equal((ConditionSeverity.Blocking, true), (paper.Severity, paper.IsCertain));
    }

    [Theory]
    [InlineData("toner-low")]
    [InlineData("media-low-error")]
    [InlineData("opc-near-eol-error")]
    public void What_only_runs_low_is_never_the_cause_of_a_stop(string reason)
    {
        var status = Read(Printer(5, reason));

        Assert.Equal((ConditionKind.Other, ConditionSeverity.Blocking, false), (status.Conditions[0].Kind, status.Conditions[0].Severity, status.Conditions[0].IsCertain));
        Assert.Equal(ConditionSeverity.Attention, status.Conditions[1].Severity);
    }

    [Fact]
    public void An_open_door_comes_before_the_paper_it_hides() =>
        Assert.Equal([ConditionKind.CoverOpen, ConditionKind.PaperEmpty], Read(Printer(5, "media-empty-error", "door-open-error")).Conditions.Select(c => c.Kind));

    [Theory]
    [InlineData("Waste ink pad near end of life.", "Waste ink pad near end of life")]
    [InlineData("Service\r\n  required\t(E-51)", "Service required (E-51)")]
    [InlineData("Call \u202Eecivres\u200B", "Call ecivres")] // marks that turn the text around
    [InlineData("Call\U000E0041 \u06A9\u200C\u0645", "Call \u06A9\u200C\u0645")] // hidden letters go, what a language needs stays
    [InlineData("Printer stopped.", null)]
    [InlineData("Ready!", null)]
    [InlineData(" ... ", null)]
    [InlineData("", null)]
    public void Its_own_sentence_is_kept_on_one_line_unless_it_tells_nothing(string said, string? expected) =>
        Assert.Equal(expected, Read(Printer(5, "acme-odd-noise").Add("printer-state-message", Text(said))).Message);

    [Fact]
    public void A_sentence_without_end_is_cut_between_two_characters()
    {
        var message = Read(Printer(5, "other").Add("printer-state-message", Text(new string('a', 199) + "\U0001F5A8 and more"))).Message;

        Assert.Equal(new string('a', 199) + "…", message);
    }

    [Fact]
    public void Its_sentence_is_never_written_with_the_status() =>
        Assert.DoesNotContain("Alice", Read(Printer(5, "other").Add("printer-state-message", Text("Held for Alice"))).ToString());

    [Fact]
    public void Different_words_of_the_printer_are_all_kept() =>
        Assert.Equal(["acme-odd-noise", "acme-smell"], Read(Printer(3, "acme-odd-noise", "acme-smell", "acme-smell")).Conditions.Select(c => c.Reason));

    [Theory]
    [InlineData("192.168.1.20")]
    [InlineData("CN12345678")]
    public void An_address_or_a_serial_number_given_as_a_reason_is_not_kept(string reason) =>
        Assert.Equal("other", Assert.Single(Read(Printer(3, reason)).Conditions).Reason);

    [Fact]
    public void An_error_does_not_block_a_printer_that_works()
    {
        var status = Read(Printer(3, "marker-supply-empty-error", "vendor-thing"));

        Assert.Equal([(ConditionKind.SupplyEmpty, ConditionSeverity.Attention), (ConditionKind.Other, ConditionSeverity.Information)], status.Conditions.Select(c => (c.Kind, c.Severity)));
    }

    [Fact]
    public void The_same_problem_is_told_once_and_the_worst_way()
    {
        var status = Read(Printer(5, "door-open-report", "cover-open-error", "interlock-open-warning"));

        Assert.Equal((ConditionKind.CoverOpen, ConditionSeverity.Blocking), (status.Conditions.Single().Kind, status.Conditions.Single().Severity));
    }

    [Fact]
    public void A_free_text_given_as_a_reason_is_not_kept()
    {
        var status = Read(new IppAttributes().Add("printer-state", IppValue.Enum(3)).Add("printer-state-reasons", IppValue.Keyword("Call Ann at 192.168.1.20")));

        Assert.Equal("other", Assert.Single(status.Conditions).Reason);
    }

    [Fact]
    public void An_answer_without_anything_useful_is_an_unknown_state()
    {
        var status = Read(new IppAttributes().Add("printer-input-tray", Bytes(";;=;x")).Add("marker-levels", IppValue.Integer(-2)).Add("printer-supply", Bytes("")));

        Assert.Equal(PrinterState.Unknown, status.State);
        Assert.Empty(status.Trays);
        Assert.Equal(SupplyState.Unknown, Assert.Single(status.Supplies).State);
    }

    [Theory]
    [InlineData("Black S/N ABC123", "Black")]
    [InlineData("Toner (Serial Number: 99X)", "Toner")]
    [InlineData("Cyan;SN=77AA;more", "Cyan")]
    [InlineData("Black Serial#: AB123", "Black")]
    [InlineData("Black S/N: CN 12345", "Black")]
    [InlineData("Black Serial Nr. 12345", "Black")]
    [InlineData("Black SN AB 123", "Black")]
    [InlineData("HP 62 Serie", "HP 62 Serie")]
    [InlineData("Snow white 12", "Snow white 12")]
    public void The_serial_number_of_a_cartridge_is_left_out(string given, string kept) =>
        Assert.Equal(kept, Supply.Create(given, SupplyKind.Ink, [], 50).Name);

    [Fact]
    public void An_endless_name_is_read_at_once()
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        Assert.Equal(80, Supply.Create(new string('a', 100) + new string(' ', 60_000), SupplyKind.Ink, [], 50).Name.Length);
        Assert.InRange(clock.ElapsedMilliseconds, 0, 1_000);
    }

    private static PrinterStatus Read(IppAttributes printer) => IppStatusReader.Read(printer, DateTimeOffset.UnixEpoch);

    private static IppAttributes Printer(int state, params string[] reasons)
    {
        var printer = new IppAttributes().Add("printer-state", IppValue.Enum(state));
        return reasons.Length == 0 ? printer : printer.Add("printer-state-reasons", [.. reasons.Select(IppValue.Keyword)]);
    }

    private static IppValue Bytes(string text) => IppValue.Text(IppTag.OctetString, text);

    private static IppValue Text(string text) => IppValue.Text(IppTag.Text, text);
}
