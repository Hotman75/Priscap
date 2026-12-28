using PrinterApp.Devices.Status;
using PrinterApp.Printing.Jobs;
using PrinterApp.Printing.Settings;

namespace PrinterApp.Printing.Tests;

public sealed class ReadinessTests : PrintingTest
{
    private static readonly PaperChoice Photo = new(10000, 15000, "photographic-glossy");

    [Theory]
    [InlineData("normal", null)]
    [InlineData("ink-low", null)]
    [InlineData("tray-empty", ConditionKind.PaperEmpty)]
    [InlineData("jam", ConditionKind.PaperJam)]
    public async Task What_prevents_printing_is_told_before(string scenario, ConditionKind? expected)
    {
        await ChangeAsync("printer", scenario);
        var readiness = await ReadAsync();
        Assert.Equal(expected is null, readiness.IsReady);
        if (expected is not null) Assert.Contains(readiness.Obstacles, o => o.Kind == expected);
    }

    [Fact]
    public async Task A_printer_that_refuses_jobs_or_is_off_is_not_ready()
    {
        Assert.False(PrintReadiness.Of(Status(TrayState.Available, TrayState.Available) with { AcceptsJobs = false }, PaperChoice.A4).IsReady);
        var address = Address("printer");
        await ChangeAsync("printer", "offline");
        var status = await new PrinterStatusReader(address, null).ReadAsync(Cancel);
        Assert.False(PrintReadiness.Of(status, PaperChoice.A4).IsReachable);
    }

    [Fact]
    public void An_empty_photo_tray_only_matters_for_photos()
    {
        var status = Status(TrayState.Available, TrayState.Empty);
        Assert.True(PrintReadiness.Of(status, PaperChoice.A4).IsReady);
    }

    [Fact]
    public void Photo_paper_does_not_replace_ordinary_paper()
    {
        var obstacle = Assert.Single(PrintReadiness.Of(Status(TrayState.Empty, TrayState.Available), PaperChoice.A4).Obstacles);
        Assert.Equal((ConditionKind.PaperEmpty, false), (obstacle.Kind, obstacle.IsCertain));
        Assert.True(PrintReadiness.Of(Status(TrayState.Empty, TrayState.Available), Photo).IsReady);
    }

    [Theory]
    [InlineData("main", true)]
    [InlineData("photo", false)]
    [InlineData("tray-9", true)]
    public void Only_the_chosen_tray_matters(string tray, bool isReady)
    {
        var status = Status(TrayState.Available, TrayState.Empty);
        Assert.Equal(isReady, PrintReadiness.Of(status, Photo with { Tray = tray }).IsReady);
    }

    private async Task<PrintReadiness> ReadAsync() =>
        PrintReadiness.Of(await new PrinterStatusReader(Address("printer"), null).ReadAsync(Cancel), PaperChoice.A4);

    private static PrinterStatus Status(TrayState main, TrayState photo) => PrinterStatus.Empty(PrinterState.Ready, DateTimeOffset.UnixEpoch) with
    {
        Trays = [new("InputTray1", main, 210_000, 297_000, null), new("PhotoTray", photo, 100_000, 150_000, null)],
    };
}
