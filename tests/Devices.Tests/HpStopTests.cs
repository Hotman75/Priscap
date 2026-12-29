using PrinterApp.Devices.Hp;
using PrinterApp.Devices.Status;

namespace PrinterApp.Devices.Tests;

public sealed class HpStopTests
{
    [Theory]
    [InlineData("cartridgeVeryLow")]
    [InlineData("genuineHP cartridgeVeryLow inPowerSave")]
    public void It_waits_for_an_answer_about_its_ink(string words) =>
        Assert.Equal(ConditionKind.SupplyToConfirm, Assert.Single(Explain(ConditionKind.Other, words).Conditions).Kind);

    /// <summary>A stuck carriage must not be told as a question about ink.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("genuineHP")]
    [InlineData("trayEmptyOrOpen")]
    [InlineData("carriageJam cartridgeVeryLow")]
    public void Another_word_leaves_the_reason_unclear(string words) =>
        Assert.Equal(ConditionKind.Other, Assert.Single(Explain(ConditionKind.Other, words).Conditions).Kind);

    [Fact]
    public void A_clear_reason_wins() =>
        Assert.Equal(ConditionKind.PaperJam, Assert.Single(Explain(ConditionKind.PaperJam, "cartridgeVeryLow").Conditions).Kind);

    private static PrinterStatus Explain(ConditionKind kind, string words) => HpStop.Explain(
        PrinterStatus.Empty(PrinterState.Stopped, DateTimeOffset.UnixEpoch) with { Conditions = [new(kind, ConditionSeverity.Blocking, "other-error")] },
        words.Split(' ', StringSplitOptions.RemoveEmptyEntries));
}
