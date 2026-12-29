using PrinterApp.App.Ink;
using PrinterApp.Devices.Usage;

namespace PrinterApp.App.Tests;

public sealed class IdleLossTests
{
    private static readonly DateTimeOffset Start = new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void What_a_level_loses_without_a_page_is_told_apart_from_what_the_pages_took()
    {
        // Each week: three points with a page, one more at rest.
        var readings = new List<LevelReading> { At(0, 10, 100) };
        for (var week = 1; week <= 6; week++)
        {
            readings.Add(At(week * 7, 10 + week, 100 - (week * 4) + 1));
            readings.Add(At((week * 7) + 1, 10 + week, 100 - (week * 4) + 1));
            readings.Add(At((week * 7) + 3, 10 + week, 100 - (week * 4)));
        }
        var estimate = IdleLoss.Of(readings);
        Assert.Equal(0, estimate.DaysLeft);
        Assert.Equal(25, Assert.Single(estimate.Cartridges).UpkeepPercent);
        Assert.Equal(["#000000"], estimate.Cartridges[0].Colors);
    }

    [Fact]
    public void Nothing_is_told_before_a_month_nor_from_a_few_falls()
    {
        Assert.Equal((30, 0), Told(IdleLoss.Of([])));
        Assert.Equal((10, 0), Told(IdleLoss.Of([At(0, 1, 100), At(20, 1, 50)])));
        Assert.Equal((0, 0), Told(IdleLoss.Of([At(0, 1, 100), At(40, 1, 50)])));
        // Five falls of one point: the steps of the printer would weigh more than its cleanings.
        Assert.Equal((0, 0), Told(IdleLoss.Of([.. Enumerable.Range(0, 6).Select(i => At(i * 10, 1, 100 - i))])));
    }

    [Fact]
    public void Ink_told_a_moment_after_its_page_belongs_to_the_page()
    {
        var readings = new List<LevelReading> { At(0, 1, 100) };
        for (var i = 1; i <= 6; i++)
        {
            readings.Add(At(i * 7, 1 + i, 100 - (i * 5) + 5));
            // The app may have been closed in between: when the ink left is then not known.
            readings.Add(At((i * 7) + (i % 2 == 0 ? 2 : TimeSpan.FromMinutes(5).TotalDays), 1 + i, 100 - (i * 5)));
        }
        Assert.Equal(0, Assert.Single(IdleLoss.Of(readings).Cartridges).UpkeepPercent);
    }

    [Fact]
    public void A_new_cartridge_starts_again_and_a_level_that_hesitates_loses_nothing()
    {
        int[] levels = [50, 50, 40, 30, 20, 10, 100, 90];
        var estimate = IdleLoss.Of([.. levels.Select((l, i) => At(i * 7, 1, l))]);
        Assert.Equal(100, Assert.Single(estimate.Cartridges).UpkeepPercent);

        int[] hesitating = [50, 48, 50, 48, 50, 48, 50, 48, 50, 48, 50, 48, 50, 48];
        Assert.Empty(IdleLoss.Of([.. hesitating.Select((l, i) => At(i * 7, 1, l))]).Cartridges);
    }

    [Fact]
    public void A_cartridge_taken_out_or_a_step_that_hesitates_takes_no_ink()
    {
        // Ten points with each page. Between pages, an empty reading, then a step down and up.
        int[] levels = [100, 100, 0, 100, 90, 80, 80, 70, 80, 70, 60, 50, 50];
        long[] pages = [1, 1, 1, 1, 2, 3, 3, 3, 3, 4, 5, 6, 6];
        var estimate = IdleLoss.Of([.. levels.Select((l, i) => At(i * 7, pages[i], l))]);
        Assert.Equal(0, Assert.Single(estimate.Cartridges).UpkeepPercent);
    }

    [Fact]
    public void A_counter_that_changed_is_not_a_rest()
    {
        var readings = Enumerable.Range(0, 7).Select(i => At(i * 7, 100 - i, 100 - (i * 5)));
        Assert.Equal(0, Assert.Single(IdleLoss.Of([.. readings]).Cartridges).UpkeepPercent);
    }

    private static (int, int) Told(Bridge.Contract.InkEstimate estimate) => (estimate.DaysLeft, estimate.Cartridges.Count);

    private static LevelReading At(double days, long pages, int percent) =>
        new(Start.AddDays(days), Start.AddDays(days), pages, PageCounter.Standard, [new("#000000", 0, percent)]);
}
