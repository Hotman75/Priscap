using PrinterApp.App.Printers;
using PrinterApp.App.Tests.Tools;
using PrinterApp.Bridge.Contract;
using PrinterApp.Devices.Usage;
using PrinterApp.Storage.Files;
using PrinterApp.Tests;

namespace PrinterApp.App.Tests;

public sealed class PauseRemindersTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private readonly Guid _printer = Guid.NewGuid();

    [Fact]
    public void What_was_asked_is_kept_until_it_is_stopped()
    {
        Assert.Null(Open().Of(_printer));
        Open().Set(_printer, 6);
        Assert.Equal(6, Open().Of(_printer));
        Open().Set(_printer, null);
        Assert.Null(Open().Of(_printer));
    }

    [Fact]
    public void What_cannot_be_saved_is_not_said_to_be()
    {
        Open().Set(_printer, 6);
        using (File.Open(Path.Combine(_folder.Root, "pause-reminders.json"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var reminders = new PauseReminders(new DataFolder(_folder.Root), _ => { });
            Assert.Throws<IOException>(() => reminders.Set(_printer, null));
        }
        Assert.Equal(6, Open().Of(_printer));
    }

    [Fact]
    public void Reminders_out_of_reach_at_the_start_come_back()
    {
        Open().Set(_printer, 6);
        var clock = new SetClock();
        var failures = 0;
        PauseReminders reminders;
        using (File.Open(Path.Combine(_folder.Root, "pause-reminders.json"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            reminders = new(new DataFolder(_folder.Root), _ => failures++, clock);
            for (var i = 0; i < 5; i++) Assert.Null(reminders.Of(_printer));
            Assert.Equal(1, failures);
        }
        clock.Now += PauseReminders.RetryAfter;
        Assert.Equal(6, reminders.Of(_printer));
    }

    [Fact]
    public void Removed_printers_leave_nothing()
    {
        var other = Guid.NewGuid();
        var reminders = Open();
        reminders.Set(_printer, 6);
        reminders.Set(other, 100_000);
        reminders.KeepOnly([other]);
        Assert.Null(Open().Of(_printer));
        Assert.Equal(90, Open().Of(other));
    }

    [Fact]
    public void A_pause_is_told_from_the_day_that_was_asked()
    {
        var clock = new SetClock();
        var reminders = Open();
        var pauses = new PrintingPauses(new DataFolder(_folder.Root), clock, e => throw e, reminders.Of);
        reminders.Set(_printer, 6);
        var pages = new PageCount(100, default);
        pauses.Note(_printer, pages);
        clock.Now += TimeSpan.FromDays(5);
        Assert.False(pauses.Note(_printer, pages));
        clock.Now += TimeSpan.FromDays(1);
        Assert.True(pauses.Note(_printer, pages));
        Assert.Equal(new PrinterPause(6, false), pauses.Of(_printer));
        reminders.Set(_printer, null);
        Assert.Null(pauses.Of(_printer));
    }

    private PauseReminders Open() => new(new DataFolder(_folder.Root), e => throw e);

    public void Dispose() => _folder.Dispose();
}
