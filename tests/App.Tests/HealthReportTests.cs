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

    private static void Match<TFrom, TTo>() where TFrom : struct, Enum where TTo : struct, Enum
    {
        foreach (var value in Enum.GetValues<TFrom>()) Assert.Equal(value.ToString(), HealthReport.Same<TTo>(value).ToString());
    }
}
