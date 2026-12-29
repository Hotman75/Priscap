using PrinterApp.App.Scanning;
using PrinterApp.App.Tests.Tools;
using PrinterApp.Storage.Files;
using PrinterApp.Tests;

namespace PrinterApp.App.Tests;

public sealed class FeederIncidentsTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private readonly SetClock _clock = new();
    private readonly Guid _printer = Guid.NewGuid();

    [Fact]
    public void They_add_up_from_one_start_to_the_next()
    {
        Assert.Equal(1, Open().Add(_printer, 0));
        _clock.Now += TimeSpan.FromDays(3);
        Assert.Equal(2, Open().Add(_printer, 2));
        Assert.Equal(1, Open().Add(Guid.NewGuid(), 0));
    }

    [Fact]
    public void Trying_again_with_the_sheet_still_in_the_way_is_the_same_one()
    {
        Assert.Equal(1, Open().Add(_printer, 2));
        _clock.Now += TimeSpan.FromMinutes(1);
        Assert.Equal(1, Open().Add(_printer, 0));
        Assert.Equal(2, Open().Add(_printer, 1));
    }

    [Fact]
    public void An_empty_entry_in_the_file_is_left_out()
    {
        Open().Add(_printer, 0);
        var path = Path.Combine(_folder.Root, "feeder-incidents.json");
        var stored = File.ReadAllText(path);
        var start = stored.IndexOf('[') + 1;
        File.WriteAllText(path, stored.Insert(start, "null,"));
        Assert.Equal(2, Open().Add(_printer, 1));
    }

    [Fact]
    public void Printers_no_longer_known_are_left_out()
    {
        var kept = Guid.NewGuid();
        Open().Add(_printer, 0);
        Open().Add(kept, 0);
        Open().KeepOnly([kept]);
        Assert.Equal(1, Open().Add(_printer, 1));
        Assert.Equal(2, Open().Add(kept, 1));
    }

    [Fact]
    public void Old_ones_are_forgotten()
    {
        Open().Add(_printer, 0);
        _clock.Now += FeederIncidents.Memory + TimeSpan.FromMinutes(1);
        Assert.Equal(1, Open().Add(_printer, 0));
    }

    [Fact]
    public void One_from_a_clock_that_was_ahead_does_not_count()
    {
        Open().Add(_printer, 0);
        _clock.Now -= TimeSpan.FromDays(400);
        Assert.Equal(1, Open().Add(_printer, 0));
    }

    [Fact]
    public void Enough_good_pages_clear_them_and_fewer_do_not()
    {
        Open().Add(_printer, 0);
        Open().AddGood(_printer, FeederIncidents.PagesThatClear - 1);
        _clock.Now += FeederIncidents.SameIncident;
        Assert.Equal(2, Open().Add(_printer, 0));
        Open().AddGood(_printer, FeederIncidents.PagesThatClear - 1);
        Open().AddGood(_printer, 1);
        Assert.Equal(1, Open().Add(_printer, 0));
    }

    [Fact]
    public void Nothing_is_kept_of_a_printer_that_was_removed()
    {
        Open().Add(_printer, 0);
        Open().Forget(_printer);
        Assert.Equal(1, Open().Add(_printer, 0));
    }

    [Fact]
    public void Those_out_of_reach_at_the_start_come_back()
    {
        Open().Add(_printer, 0);
        FeederIncidents incidents;
        using (File.Open(Path.Combine(_folder.Root, "feeder-incidents.json"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            incidents = new(new DataFolder(_folder.Root), _clock, _ => { });
            Assert.Equal(1, incidents.Add(_printer, 0));
        }
        _clock.Now += FeederIncidents.SameIncident;
        Assert.Equal(3, incidents.Add(_printer, 0));
        _clock.Now += FeederIncidents.SameIncident;
        Assert.Equal(4, Open().Add(_printer, 0));
    }

    public void Dispose() => _folder.Dispose();

    private FeederIncidents Open() => new(new DataFolder(_folder.Root), _clock, e => throw e);
}
