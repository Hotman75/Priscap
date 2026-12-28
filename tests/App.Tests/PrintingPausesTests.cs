using PrinterApp.App.Printers;
using PrinterApp.App.Tests.Tools;
using PrinterApp.Bridge.Contract;
using PrinterApp.Devices.Usage;
using PrinterApp.Storage.Files;
using PrinterApp.Tests;

namespace PrinterApp.App.Tests;

public sealed class PrintingPausesTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private readonly SetClock _clock = new();
    private readonly Guid _printer = Guid.NewGuid();

    [Fact]
    public void A_counter_that_stays_the_same_is_a_pause()
    {
        var pauses = Open();
        Assert.False(Note(pauses, 100));
        _clock.Now += TimeSpan.FromDays(29);
        Assert.False(Note(pauses, 100));
        _clock.Now += TimeSpan.FromDays(3);
        Assert.True(Note(pauses, 100));
        Assert.Equal(new PrinterPause(32, false), pauses.Of(_printer));
        Assert.False(Note(pauses, 100));
        Assert.Null(pauses.Of(Guid.NewGuid()));
    }

    [Fact]
    public void What_was_not_read_again_is_not_told()
    {
        var pauses = Open();
        Note(pauses, 100);
        _clock.Now += TimeSpan.FromDays(35);
        Assert.Null(pauses.Of(_printer));
        Note(pauses, 100);
        _clock.Now += TimeSpan.FromDays(3);
        Assert.Null(pauses.Of(_printer));

        var later = Open();
        Assert.Null(later.Of(_printer));
        Assert.True(Note(later, 100));
        Assert.Equal(38, later.Of(_printer)?.Days);
    }

    [Fact]
    public void A_file_that_was_locked_at_the_start_is_not_lost()
    {
        var other = Guid.NewGuid();
        var first = Open();
        Note(first, 100);
        first.Note(other, new(7, PageCounter.Hp));
        _clock.Now += TimeSpan.FromDays(31);

        PrintingPauses pauses;
        using (File.Open(_folder["printing-pauses.json"], FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            pauses = Open();
            Assert.False(Note(pauses, 100));
        }
        Assert.True(Note(pauses, 100));
        Assert.Equal(31, pauses.Of(_printer)?.Days);
        Assert.Contains(other.ToString(), File.ReadAllText(_folder["printing-pauses.json"]));
    }

    [Fact]
    public void Any_print_ends_the_pause()
    {
        var pauses = Open();
        Note(pauses, 100);
        _clock.Now += TimeSpan.FromDays(40);
        Note(pauses, 100);
        pauses.MarkRead(_printer);
        Assert.Equal(new PrinterPause(40, true), pauses.Of(_printer));
        Assert.True(Note(pauses, 101));
        Assert.Null(pauses.Of(_printer));
        _clock.Now += TimeSpan.FromDays(40);
        Note(pauses, 101);
        Assert.Equal(new PrinterPause(40, false), pauses.Of(_printer));
    }

    [Fact]
    public void Two_counters_are_never_compared()
    {
        var pauses = Open();
        Note(pauses, 100);
        _clock.Now += TimeSpan.FromDays(40);
        pauses.Note(_printer, new(100, PageCounter.Standard));
        Assert.Null(pauses.Of(_printer));
    }

    [Fact]
    public void The_counter_is_read_by_one_at_a_time_and_not_too_often()
    {
        var pauses = Open();
        Assert.True(pauses.TryBegin(_printer));
        Assert.False(pauses.TryBegin(_printer));
        pauses.End(_printer, hasSucceeded: false);
        Assert.False(pauses.TryBegin(_printer));
        _clock.Now += TimeSpan.FromMinutes(5);
        Assert.True(pauses.TryBegin(_printer));
        Note(pauses, 100);
        pauses.End(_printer, hasSucceeded: true);
        _clock.Now += TimeSpan.FromMinutes(5);
        Assert.False(pauses.TryBegin(_printer));

        _clock.Now += TimeSpan.FromDays(30);
        Assert.True(pauses.TryBegin(_printer));
        Note(pauses, 100);
        pauses.End(_printer, hasSucceeded: true);
        _clock.Now += TimeSpan.FromMinutes(5);
        Assert.True(pauses.TryBegin(_printer));
        pauses.End(_printer, hasSucceeded: true);
        _clock.Now -= TimeSpan.FromDays(400);
        Assert.True(pauses.TryBegin(_printer));
    }

    [Fact]
    public void A_clock_put_back_starts_again_and_a_removed_printer_is_forgotten()
    {
        var pauses = Open();
        Note(pauses, 100);
        _clock.Now -= TimeSpan.FromDays(100);
        Note(pauses, 100);
        _clock.Now += TimeSpan.FromDays(31);
        Note(pauses, 100);
        Assert.Equal(31, pauses.Of(_printer)?.Days);
        var next = Open();
        next.KeepOnly([]);
        Assert.False(Note(next, 100));
        Assert.Null(next.Of(_printer));
        pauses.Forget(_printer);
        Assert.Null(pauses.Of(_printer));
    }

    public void Dispose() => _folder.Dispose();

    private bool Note(PrintingPauses pauses, long pages) => pauses.Note(_printer, new(pages, PageCounter.Hp));

    private PrintingPauses Open() => new(new DataFolder(_folder.Root), _clock, _ => { });
}
