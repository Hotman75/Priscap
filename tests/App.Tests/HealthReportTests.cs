using PrinterApp.App.Printers;
using PrinterApp.Bridge.Contract;
using PrinterApp.Devices.Status;

namespace PrinterApp.App.Tests;

public sealed class HealthReportTests
{
    /// <summary>Sent to the interface by name: none may be missing there.</summary>
    [Fact]
    public void Every_value_of_a_status_has_its_match_in_the_contract()
    {
        Match<PrinterState, HealthState>();
        Match<ConditionKind, HealthCauseKind>();
        Match<ConditionSeverity, HealthSeverity>();
        Match<TrayState, PaperTrayState>();
        Match<SupplyKind, PrinterSupplyKind>();
        Match<SupplyState, PrinterSupplyState>();
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(null, true)]
    public void A_printer_refuses_jobs_only_when_it_says_so(bool? said, bool expected) =>
        Assert.Equal(expected, HealthReport.Of(PrinterStatus.Empty(PrinterState.Ready, DateTimeOffset.UnixEpoch) with { AcceptsJobs = said }).AcceptsJobs);

    [Fact]
    public void The_words_of_the_printer_go_with_a_cause_that_nobody_knows()
    {
        var causes = Causes(new Condition(ConditionKind.SupplyLow, ConditionSeverity.Attention, "low") { IsCertain = true }, new Condition(ConditionKind.Other, ConditionSeverity.Blocking, "odd") { IsCertain = false });

        Assert.Equal([(HealthCauseKind.Other, "Odd noise"), (HealthCauseKind.SupplyLow, null)], causes.Select(c => (c.Kind, c.Message)));
    }

    [Fact]
    public void They_are_left_out_when_they_may_be_about_something_known()
    {
        Assert.All(Causes(new Condition(ConditionKind.Other, ConditionSeverity.Blocking, "odd") { IsCertain = false }, new Condition(ConditionKind.PaperJam, ConditionSeverity.Blocking, "jam") { IsCertain = true }), c => Assert.Null(c.Message));
        Assert.All(Causes(new Condition(ConditionKind.Other, ConditionSeverity.Information, "odd") { IsCertain = false }), c => Assert.Null(c.Message));
        Assert.Empty(Causes());
    }

    [Fact]
    public void They_are_never_written_with_the_cause() =>
        Assert.DoesNotContain("Odd noise", Causes(new Condition(ConditionKind.Other, ConditionSeverity.Blocking, "odd"))[0].ToString());

    private static IReadOnlyList<HealthCause> Causes(params Condition[] conditions) =>
        HealthReport.Of(PrinterStatus.Empty(PrinterState.Stopped, DateTimeOffset.UnixEpoch) with { Conditions = conditions, Message = "Odd noise" }).Causes;

    private static void Match<TFrom, TTo>() where TFrom : struct, Enum where TTo : struct, Enum
    {
        foreach (var value in Enum.GetValues<TFrom>()) Assert.Equal(value.ToString(), HealthReport.Same<TTo>(value).ToString());
    }
}
