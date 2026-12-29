using PrinterApp.Devices.Status;
using Xunit;

namespace PrinterApp.Devices.Tests.Status;

public class ReasonWordsTests
{
    /// <summary>The only ones that say nothing precise by themselves.</summary>
    private static readonly string[] Vague = ["other", "unknown", "stopped-partly"];

    [Fact]
    public void Every_registered_reason_has_a_meaning()
    {
        using var stream = typeof(ReasonWordsTests).Assembly.GetManifestResourceStream("registered-reasons")!;
        using var reader = new StreamReader(stream);
        // One of them is registered with a capital letter.
        var words = reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(w => w[0] != '#').Select(w => w.ToLowerInvariant()).ToList();
        Assert.True(words.Count > 800);
        Assert.Equal(Vague.Order(), words.Where(w => ReasonWords.Meaning(w) == ConditionKind.Other).Order());
    }

    [Theory]
    [InlineData("stapler-empty", ConditionKind.AccessoryEmpty)]
    [InlineData("stapler-offline", ConditionKind.AccessoryUnavailable)]
    [InlineData("puncher-full", ConditionKind.AccessoryFull)]
    [InlineData("stacker-cover-open", ConditionKind.CoverOpen)]
    [InlineData("media-path-jam", ConditionKind.PaperJam)]
    [InlineData("input-media-tray-feed-error", ConditionKind.FeedFailure)]
    [InlineData("marker-waste-toner-receptacle-almost-full", ConditionKind.WasteAlmostFull)]
    [InlineData("marker-unrecoverable-failure", ConditionKind.PartFailure)]
    [InlineData("scan-media-path-output-jam", ConditionKind.ScanFeederBlocked)]
    [InlineData("scan-media-path-input-feed-error", ConditionKind.ScanFeederBlocked)]
    [InlineData("scan-media-path-pick-roller-failure", ConditionKind.ScanFeederBlocked)]
    [InlineData("scan-media-path-output-full", ConditionKind.OutputFull)]
    [InlineData("storage-full", ConditionKind.MemoryFull)]
    [InlineData("never-heard-of", ConditionKind.Other)]
    public void The_event_tells_what_matters(string word, ConditionKind expected) => Assert.Equal(expected, ReasonWords.Meaning(word));

    [Theory]
    [InlineData("input-media-tray-feed-error", ConditionKind.FeedFailure, ConditionSeverity.Attention)]
    [InlineData("input-media-tray-feed-error-error", ConditionKind.FeedFailure, ConditionSeverity.Attention)]
    [InlineData("media-path-input-feed-error-warning", ConditionKind.FeedFailure, ConditionSeverity.Attention)]
    [InlineData("scan-media-path-input-feed-error", ConditionKind.ScanFeederBlocked, ConditionSeverity.Attention)]
    [InlineData("bander-unrecoverable-storage-error", ConditionKind.PartFailure, ConditionSeverity.Attention)]
    [InlineData("input-media-tray-feed-error-report", ConditionKind.FeedFailure, ConditionSeverity.Information)]
    [InlineData("media-empty-error", ConditionKind.PaperEmpty, ConditionSeverity.Attention)]
    public void A_word_that_ends_like_a_severity_is_kept_whole(string reason, ConditionKind kind, ConditionSeverity severity)
    {
        var condition = Assert.Single(ConditionReader.Read(PrinterState.Ready, [reason], [], []));
        Assert.Equal((kind, severity), (condition.Kind, condition.Severity));
    }

    [Theory]
    [InlineData("cover-closed")]
    [InlineData("input-media-tray-added")]
    [InlineData("marker-turned-on")]
    [InlineData("resuming")]
    public void What_is_normal_is_not_told(string word)
    {
        Assert.Null(ReasonWords.Meaning(word));
        Assert.Empty(ConditionReader.Read(PrinterState.Ready, [word + "-report"], [], []));
    }

    [Fact]
    public void A_stopped_printer_that_only_tells_normal_things_is_still_stopped()
    {
        var condition = Assert.Single(ConditionReader.Read(PrinterState.Stopped, ["cover-closed"], [], []));
        Assert.Equal((ConditionKind.Other, ConditionSeverity.Blocking, false), (condition.Kind, condition.Severity, condition.IsCertain));
    }

    [Theory]
    [InlineData("marker-life-almost-over-error")]
    [InlineData("stapler-almost-empty")]
    public void What_is_to_come_never_stops_the_printer(string reason) =>
        Assert.DoesNotContain(ConditionReader.Read(PrinterState.Stopped, [reason], [], []), c => c.Reason == reason && c.Severity == ConditionSeverity.Blocking);
}
