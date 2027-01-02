using PrinterApp.App.Tests.Tools;
using PrinterApp.App.Upkeep;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Storage.Files;

namespace PrinterApp.App.Tests;

public sealed class UpkeepServiceTests : PrintTest
{
    private readonly SetClock _clock = new();

    [Fact]
    public async Task Two_cleanings_in_a_day_call_for_a_rest()
    {
        var printer = await AddPrinterAsync("hp");
        var upkeep = Upkeep();
        Assert.Equal(new UpkeepState(false, 0, false, null), upkeep.Read(printer));

        Assert.True((await upkeep.BeginCleaningAsync(printer, Cancel)).IsCleaning);
        Assert.Equal(new UpkeepState(false, 1, false, null), (await upkeep.EndCleaningAsync(printer, Cancel)).State);

        _clock.Now += TimeSpan.FromHours(1);
        // The app was closed while the printer was cleaning.
        await upkeep.BeginCleaningAsync(printer, Cancel);
        Assert.Equal(new UpkeepState(false, 2, true, null), (await Upkeep().EndCleaningAsync(printer, Cancel)).State);

        _clock.Now += TimeSpan.FromHours(23);
        Assert.Equal(new UpkeepState(false, 1, false, null), Upkeep().Read(printer));
    }

    [Fact]
    public async Task The_levels_are_compared_except_of_a_cartridge_that_was_replaced()
    {
        var printer = await AddPrinterAsync("hp");
        await Upkeep().BeginCleaningAsync(printer, Cancel);
        var kept = await File.ReadAllTextAsync(KeptPath, Cancel);
        // The simulated printer always tells 10 and 90.
        var before = kept.Replace(": 10", ": 13", StringComparison.Ordinal).Replace(": 90", ": 60", StringComparison.Ordinal);
        Assert.NotEqual(kept, before);
        await File.WriteAllTextAsync(KeptPath, before, Cancel);

        var level = Assert.Single((await Upkeep().EndCleaningAsync(printer, Cancel)).Levels);
        Assert.Equal((3, 13, 10), (level.Colors.Count, level.Before, level.After));
    }

    [Fact]
    public async Task A_second_click_does_not_count_a_second_cleaning()
    {
        var printer = await AddPrinterAsync("hp");
        var upkeep = Upkeep();
        await upkeep.BeginCleaningAsync(printer, Cancel);
        await upkeep.EndCleaningAsync(printer, Cancel);
        var again = await upkeep.EndCleaningAsync(printer, Cancel);
        Assert.Empty(again.Levels);
        Assert.Equal(1, again.State.RecentCleanings);
    }

    [Fact]
    public async Task A_cleaning_that_was_not_done_does_not_count()
    {
        var printer = await AddPrinterAsync("hp");
        var upkeep = Upkeep();
        await upkeep.BeginCleaningAsync(printer, Cancel);
        Assert.Equal(new UpkeepState(false, 0, false, null), upkeep.AbandonCleaning(printer));
    }

    [Fact]
    public async Task A_printer_that_does_not_answer_can_still_be_cleaned()
    {
        var printer = await AddPrinterAsync("hp");
        await ChangeAsync("hp", "offline");
        var upkeep = Upkeep();
        Assert.True((await upkeep.BeginCleaningAsync(printer, Cancel)).IsCleaning);
        var end = await upkeep.EndCleaningAsync(printer, Cancel);
        Assert.Empty(end.Levels);
        Assert.Equal(1, end.State.RecentCleanings);
    }

    [Fact]
    public async Task The_reminder_is_for_the_next_day_and_can_be_taken_back()
    {
        var printer = await AddPrinterAsync("hp");
        var upkeep = Upkeep();
        upkeep.Remind(new(printer, IsWanted: true));
        Assert.Equal((_clock.Now + TimeSpan.FromDays(1)).ToUnixTimeMilliseconds(), Upkeep().Read(printer).RemindAt);
        Assert.Null(upkeep.Remind(new(printer, IsWanted: false)).RemindAt);
    }

    [Fact]
    public async Task Another_cleaning_puts_the_reminder_off()
    {
        var printer = await AddPrinterAsync("hp");
        var upkeep = Upkeep();
        upkeep.Remind(new(printer, IsWanted: true));
        _clock.Now += TimeSpan.FromHours(20);
        await upkeep.BeginCleaningAsync(printer, Cancel);
        var state = (await upkeep.EndCleaningAsync(printer, Cancel)).State;
        Assert.Equal((_clock.Now + TimeSpan.FromDays(1)).ToUnixTimeMilliseconds(), state.RemindAt);
    }

    [Fact]
    public async Task Nothing_is_kept_of_a_printer_that_was_removed()
    {
        var printer = await AddPrinterAsync("hp");
        var upkeep = Upkeep();
        upkeep.Remind(new(printer, IsWanted: true));
        Assert.Contains(printer, await File.ReadAllTextAsync(KeptPath, Cancel));
        Printers.Remove(printer);
        Assert.DoesNotContain(printer, await File.ReadAllTextAsync(KeptPath, Cancel));
    }

    [Theory]
    [InlineData("{")]
    [InlineData("""{"version":1,"data":{"PRINTER":{"cleanings":null}}}""")]
    [InlineData("""{"version":1,"data":{"PRINTER":{"cleanings":[],"started":{"at":"2026-06-01T00:00:00+00:00","levels":null}}}}""")]
    public async Task A_damaged_file_is_as_good_as_none(string content)
    {
        var printer = await AddPrinterAsync("hp");
        await File.WriteAllTextAsync(KeptPath, content.Replace("PRINTER", printer, StringComparison.Ordinal), Cancel);
        Assert.Equal(new UpkeepState(false, 0, false, null), Upkeep().Read(printer));
    }

    [Fact]
    public async Task The_test_page_is_printed_like_any_document_and_leaves_nothing_open()
    {
        var printer = await AddPrinterAsync("hp");
        Assert.True((await Upkeep().PrintTestPageAsync(new(printer, "Test page", "KCMY", false), Cancel)).IsStarted);
        var end = await EndAsync();
        Assert.Equal((PrintStage.Completed, 1, "Test page"), (end.Stage, end.ToPrint, end.DocumentName));
        Assert.Single(Device("hp").Printed!.Documents);
        Assert.Empty(Reported);
    }

    [Theory]
    [InlineData("KCM")]
    [InlineData("K)(Y")]
    [InlineData("kcmy")]
    public async Task Only_four_capital_letters_are_drawn(string letters)
    {
        var printer = await AddPrinterAsync("hp");
        await Assert.ThrowsAsync<ArgumentException>(() => Upkeep().PrintTestPageAsync(new(printer, "Test page", letters, false), Cancel));
    }

    private string KeptPath => Path.Combine(DataPath, "upkeep.json");

    private UpkeepService Upkeep() => new(Printers, Printing, Documents.Shelf, new DataFolder(DataPath), _ => { }, _clock);
}
