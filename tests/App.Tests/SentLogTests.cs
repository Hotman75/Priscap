using PrinterApp.App.Printers;
using PrinterApp.App.Tests.Tools;
using PrinterApp.Bridge.Contract;
using PrinterApp.Devices.Settings;
using PrinterApp.Devices.Writing;
using PrinterApp.Storage.Files;
using PrinterApp.Tests;

namespace PrinterApp.App.Tests;

public sealed class SentLogTests : IDisposable
{
    private static readonly Guid Printer = Guid.NewGuid();

    private readonly TemporaryFolder _folder = new();
    private readonly SetClock _clock = new();
    private readonly HashSet<Guid> _kept = [Printer];

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void An_action_is_kept_seven_days_and_the_latest_comes_first()
    {
        var log = Open();
        log.Put(Printer, Sent(SentResult.Accepted));
        _clock.Now += TimeSpan.FromDays(6);
        log.Put(Printer, Sent(SentResult.NotResumed));
        Assert.Equal([SentResult.NotResumed, SentResult.Accepted], Results(Open()));
        _clock.Now += TimeSpan.FromDays(2);
        Assert.Equal([SentResult.NotResumed], Results(log));
        Assert.Equal([SentResult.NotResumed], Results(Open()));
    }

    [Fact]
    public void What_came_of_an_action_replaces_what_was_written_before_the_answer()
    {
        var log = Open();
        var sent = Sent(SentResult.Unknown);
        log.Put(Printer, sent);
        Assert.Equal([SentResult.Unknown], Results(Open()));
        log.Put(Printer, sent with { Result = SentResult.Accepted });
        Assert.Equal([SentResult.Accepted], Results(Open()));
    }

    [Fact]
    public void Nothing_is_kept_of_a_printer_that_was_removed()
    {
        var log = Open();
        log.Put(Printer, Sent(SentResult.Accepted));
        _kept.Clear();
        log.Forget(Printer);
        // The answer of the printer may come after.
        log.Put(Printer, Sent(SentResult.Accepted));
        Assert.Empty(Results(log));
        Assert.Empty(Results(Open()));
    }

    [Fact]
    public void What_was_sent_while_the_file_was_locked_is_written_down_after()
    {
        var gone = Guid.NewGuid();
        _kept.Add(gone);
        var before = Open();
        before.Put(Printer, Sent(SentResult.Accepted));
        before.Put(gone, Sent(SentResult.Accepted));

        SentLog log;
        using (File.Open(_folder["sent-actions.json"], FileMode.Open, FileAccess.Read, FileShare.None))
        {
            log = Open(_ => { });
            _clock.Now += TimeSpan.FromHours(1);
            log.Put(Printer, Sent(SentResult.NotResumed));
            log.Forget(gone);
            Assert.Equal([SentResult.NotResumed], Results(log));
        }
        Assert.Equal([SentResult.NotResumed, SentResult.Accepted], Results(log));
        var next = Open();
        Assert.Equal([SentResult.NotResumed, SentResult.Accepted], Results(next));
        Assert.Empty(next.Of(gone).Actions);
    }

    [Fact]
    public void A_log_that_cannot_be_saved_or_read_stops_nothing()
    {
        var reports = new List<Exception>();
        Directory.CreateDirectory(_folder["sent-actions.json.tmp"]);
        var log = Open(reports.Add);
        log.Put(Printer, Sent(SentResult.Accepted));
        Assert.Equal([SentResult.Accepted], Results(log));
        Assert.Single(reports);
        Directory.Delete(_folder["sent-actions.json.tmp"]);

        File.WriteAllText(_folder["sent-actions.json"], "{ cut");
        Assert.Empty(Results(Open(reports.Add)));
        Assert.Equal(2, reports.Count);
    }

    [Theory]
    [InlineData(nameof(WriteOutcome.Unverified), null, SentResult.Unknown)]
    [InlineData(nameof(WriteOutcome.Unverified), true, SentResult.Accepted)]
    [InlineData(nameof(WriteOutcome.Done), false, SentResult.NotResumed)]
    [InlineData(nameof(WriteOutcome.NotTaken), true, SentResult.Accepted)]
    [InlineData(nameof(WriteOutcome.DoneWithOtherChanges), true, SentResult.AcceptedWithOtherChanges)]
    [InlineData(nameof(WriteOutcome.DoneWithOtherChanges), false, SentResult.AcceptedWithOtherChanges)]
    public void What_the_printer_does_in_the_end_decides(string outcome, bool? hasGoneOn, SentResult expected)
    {
        var log = Open();
        var attempt = new SentAttempt(log, Printer, _clock);
        var write = PrinterWrite.ContinueWithCartridge("CMY");
        attempt.Note(write, WriteOutcome.Unverified);
        attempt.Note(write, Enum.Parse<WriteOutcome>(outcome));
        attempt.Conclude(hasGoneOn);
        Assert.Equal([expected], Results(log));
    }

    [Fact]
    public void A_setting_that_was_not_taken_kept_its_value()
    {
        var log = Open();
        var attempt = new SentAttempt(log, Printer, _clock);
        var write = PrinterWrite.SleepAfter(10);
        attempt.Note(write, WriteOutcome.Unverified);
        attempt.Note(write, WriteOutcome.NotTaken);
        var sent = Assert.Single(Open().Of(Printer).Actions);
        Assert.Equal((SentActionKind.Sleep, 10, SentResult.NotTaken), (sent.Kind, sent.Minutes, sent.Result));
    }

    [Fact]
    public void What_an_earlier_version_wrote_is_still_read()
    {
        Open().Put(Printer, Sent(SentResult.Accepted));
        var file = Path.Combine(_folder.Root, "sent-actions.json");
        var text = File.ReadAllText(file);
        var earlier = System.Text.RegularExpressions.Regex.Replace(text, ",\\s*\"(minutes|sound|language)\":\\s*null", "");
        Assert.NotEqual(text, earlier);
        File.WriteAllText(file, earlier);
        var sent = Assert.Single(Open().Of(Printer).Actions);
        Assert.Equal((null, null, null), (sent.Minutes, sent.Sound, sent.Language));
    }

    [Theory]
    [InlineData("null")]
    [InlineData("\"<b>\"")]
    public void A_language_that_a_damaged_file_no_longer_tells_is_not_shown(string damaged)
    {
        new SentAttempt(Open(), Printer, _clock).Note(PrinterWrite.ScreenLanguageTo(LanguageCode.Read("zh-TW")!.Value), WriteOutcome.Done);
        Assert.Equal("zh-TW", Assert.Single(Open().Of(Printer).Actions).Language);
        var file = Path.Combine(_folder.Root, "sent-actions.json");
        var text = File.ReadAllText(file);
        var broken = text.Replace("\"zh-TW\"", damaged, StringComparison.Ordinal);
        Assert.NotEqual(text, broken);
        File.WriteAllText(file, broken);
        Assert.Empty(Open().Of(Printer).Actions);
    }

    [Theory]
    [InlineData("null", false)]
    [InlineData("99", true)]
    public void A_sound_that_a_damaged_file_no_longer_tells_is_not_shown(string damaged, bool isReported)
    {
        var log = Open();
        new SentAttempt(log, Printer, _clock).Note(PrinterWrite.KeySoundAt(SoundLevel.Loud), WriteOutcome.Done);
        Assert.Equal(KeySoundLevel.Loud, Assert.Single(Open().Of(Printer).Actions).Sound);
        var file = Path.Combine(_folder.Root, "sent-actions.json");
        var text = File.ReadAllText(file);
        var broken = System.Text.RegularExpressions.Regex.Replace(text, "\"sound\":\\s*[^,}\\s]+", $"\"sound\": {damaged}");
        Assert.NotEqual(text, broken);
        File.WriteAllText(file, broken);
        // A number is no sound at all: the file is set aside, and that is said.
        var reported = new List<Exception>();
        Assert.Empty(Open(reported.Add).Of(Printer).Actions);
        Assert.Equal(isReported, reported.Count > 0);
    }

    private SentLog Open(Action<Exception> report) => new(new DataFolder(_folder.Root), _clock, _kept.Contains, report);

    private SentLog Open() => new(new DataFolder(_folder.Root), _clock, _kept.Contains, ex => Assert.Fail(ex.ToString()));

    private SentRecord Sent(SentResult result) => new(Guid.NewGuid(), _clock.Now, SentActionKind.ContinueWithCartridge, ["#000000"], result);

    private static IEnumerable<SentResult> Results(SentLog log) => log.Of(Printer).Actions.Select(a => a.Result);
}
