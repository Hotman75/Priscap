using PrinterApp.App.Scanning;
using PrinterApp.Scanning;

namespace PrinterApp.App.Tests;

public sealed class FeederDiagnosisTests
{
    [Theory]
    [InlineData(ScanError.FeederMisfeed, "scannerAdfMispick")]
    [InlineData(ScanError.FeederOpen, "scannerAdfMispick", "scannerAdfDoorOpen")]
    [InlineData(ScanError.FeederJam, "scannerAdfDoorOpen", "scannerAdfMispick", "scannerAdfJam")]
    [InlineData(ScanError.FeederJam, "scan-media-path-input-feed-error", "scan-media-path-jam")]
    [InlineData(ScanError.FeederJam, "scan-media-path-input-jam")]
    [InlineData(ScanError.FeederJam, "scan-media-path-output-jam")]
    [InlineData(ScanError.FeederJam, "scan-media-path-output-feed-error")]
    [InlineData(ScanError.FeederMisfeed, "scan-media-path-input-feed-error")]
    [InlineData(ScanError.FeederMisfeed, "scan-media-path-pick-roller-failure")]
    public async Task Names_what_must_be_dealt_with_first(ScanError expected, params string[] alerts) =>
        Assert.Equal(expected, (await ExplainAsync(new(ScanError.Failed), alerts)).Error);

    [Theory]
    [InlineData(ScanError.NotStarted, null, true)]
    [InlineData(ScanError.SheetsLeft, null, true)]
    [InlineData(ScanError.ContactLost, null, true)]
    [InlineData(ScanError.SettingsRefused, "HTTP 409", true)]
    [InlineData(ScanError.SettingsRefused, "HTTP 400", false)]
    [InlineData(ScanError.Busy, "HTTP 503", false)]
    [InlineData(ScanError.FeederEmpty, "ScannerAdfEmpty", false)]
    [InlineData(ScanError.Unreachable, null, false)]
    public async Task Does_not_hide_an_error_that_names_its_cause(ScanError error, string? code, bool isReplaced) =>
        Assert.Equal(isReplaced ? ScanError.FeederMisfeed : error, (await ExplainAsync(new(error) { Code = code }, "scannerAdfMispick")).Error);

    [Fact]
    public async Task Keeps_the_first_code_beside_the_alert() =>
        Assert.Equal("scannerAdfMispick (HTTP 409)", (await ExplainAsync(new(ScanError.Failed) { Code = "HTTP 409" }, "scannerAdfMispick")).Code);

    [Fact]
    public async Task Keeps_the_error_when_the_printer_says_nothing_of_the_feeder()
    {
        var error = new ScanException(ScanError.Failed);

        Assert.Same(error, await ExplainAsync(error));
        Assert.Same(error, await ExplainAsync(error, "genuineHP", "inPowerSave", "media-jam", "media-path-jam"));
    }

    [Fact]
    public async Task Does_not_wait_long_for_a_printer_that_says_nothing()
    {
        var error = new ScanException(ScanError.Failed);

        Assert.Same(error, await new FeederDiagnosis([NeverAsync], TimeSpan.FromMilliseconds(50)).ExplainAsync(error, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task A_slow_source_does_not_lose_what_another_says() =>
        Assert.Equal(ScanError.FeederMisfeed, (await new FeederDiagnosis([NeverAsync, _ => Task.FromResult<IReadOnlyList<string>>(["scannerAdfMispick"])], TimeSpan.FromMilliseconds(50))
            .ExplainAsync(new(ScanError.Failed), TestContext.Current.CancellationToken)).Error);

    [Fact]
    public async Task Stops_when_the_user_stops()
    {
        using var user = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var explaining = new FeederDiagnosis([_ => Task.FromResult<IReadOnlyList<string>>(["scannerAdfJam"]), NeverAsync]).ExplainAsync(new(ScanError.Failed), user.Token);

        await user.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => explaining);
    }

    private static Task<ScanException> ExplainAsync(ScanException error, params string[] alerts) =>
        new FeederDiagnosis([_ => Task.FromResult<IReadOnlyList<string>>(alerts)]).ExplainAsync(error, TestContext.Current.CancellationToken);

    private static async Task<IReadOnlyList<string>> NeverAsync(CancellationToken cancellationToken)
    {
        await Task.Delay(Timeout.Infinite, cancellationToken);
        return [];
    }
}
