using System.Diagnostics;
using System.Net;
using PrinterApp.Scanning.Escl;
using static PrinterApp.Scanning.Tests.ScriptedScanner;

namespace PrinterApp.Scanning.Tests;

public class RudeScannerTests
{
    private static readonly ScanTicket Glass = new(new(), ScanFormat.Jpeg, "RGB24", null, null);
    private static readonly ScanTicket Feeder = Glass with { Settings = new() { Source = ScanSource.Feeder } };

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("http://192.0.2.99:8080/eSCL/ScanJobs/7")]
    [InlineData("/eSCL/ScanJobs/7/")]
    [InlineData("ScanJobs/7")]
    public async Task Stays_with_the_scanner_whatever_address_it_gives(string location)
    {
        using var device = new ScriptedScanner(async (request, _, response) =>
        {
            if (request == Post) Created(response, location);
            else if (request == Next) await WriteAsync(response, Picture);
        });

        var (pages, error) = await ScanAsync(device, Glass);

        Assert.Null(error);
        Assert.Equal(Picture, Assert.Single(pages).Data.ToArray());
        Assert.Equal((1, 1), (device.Count(Next), device.Count(Delete)));
    }

    [Theory]
    [InlineData("Canceled", "ScannerAdfLoaded", ScanError.StoppedOnDevice)]
    [InlineData("Aborted", "ScannerAdfLoaded", ScanError.Failed)]
    [InlineData("Aborted", "ScannerAdfJam", ScanError.FeederJam)]
    [InlineData("Processing", "ScannerAdfMultipickDetected", ScanError.FeederMisfeed)]
    [InlineData("Processing", "ScannerAdfHatchOpen", ScanError.FeederOpen)]
    public async Task Does_not_take_a_stopped_scan_for_a_finished_one(string job, string feeder, ScanError expected)
    {
        using var device = new ScriptedScanner(async (request, times, response) =>
        {
            if (request == Post) Created(response);
            else if (request == Status) await WriteStatusAsync(response, feeder, job);
            else if (request == Next && times == 1) await WriteAsync(response, Picture);
            else response.StatusCode = 404;
        });

        var (pages, error) = await ScanAsync(device, Feeder);

        Assert.Single(pages);
        Assert.Equal(expected, error?.Error);
    }

    [Theory]
    [InlineData("ScannerAdfLoaded", false, ScanError.NotStarted, 1)]
    [InlineData("ScannerAdfLoaded", true, ScanError.NotStarted, 0)]
    [InlineData("ScannerAdfJam", false, ScanError.FeederJam, 1)]
    public async Task Says_why_a_scan_never_started_and_leaves_nothing_behind(string feeder, bool wasThere, ScanError expected, int stops)
    {
        using var device = new ScriptedScanner(async (request, times, response) =>
        {
            // The connection is cut without any answer.
            if (request == Post) response.Abort();
            else if (request == Status && times == 1) await WriteStatusAsync(response, job: wasThere ? "Processing" : null);
            else if (request == Status) await WriteStatusAsync(response, feeder, "Pending");
        });

        var (pages, error) = await ScanAsync(device, Feeder);

        Assert.Empty(pages);
        Assert.Equal(expected, error?.Error);
        Assert.Equal((1, stops), (device.Count(Post), device.Count(Delete)));
    }

    [Fact]
    public async Task Ends_well_without_a_status()
    {
        using var device = new ScriptedScanner(async (request, times, response) =>
        {
            if (request == Post) Created(response);
            else if (request == Next && times <= 2) await WriteAsync(response, Picture);
            else response.StatusCode = 404;
        });

        var (pages, error) = await ScanAsync(device, Feeder);

        Assert.Null(error);
        Assert.Equal(2, pages.Count);
        Assert.Equal(0, device.Count(Delete));
    }

    [Fact]
    public async Task Refuses_a_page_that_is_not_a_picture()
    {
        using var device = new ScriptedScanner(async (request, _, response) =>
        {
            if (request == Post) Created(response);
            else if (request == Next) await WriteAsync(response, "<html>Sorry</html>"u8.ToArray());
        });

        Assert.Equal(ScanError.UnreadablePage, (await ScanAsync(device, Glass)).Error?.Error);
        Assert.Equal(1, device.Count(Delete));
    }

    [Theory]
    [InlineData(400, ScanError.SettingsRefused)]
    [InlineData(403, ScanError.NotAllowed)]
    [InlineData(409, ScanError.SettingsRefused)]
    [InlineData(500, ScanError.Failed)]
    public async Task Says_why_it_was_refused(int status, ScanError expected)
    {
        using var device = new ScriptedScanner(async (request, _, response) =>
        {
            if (request == Status) await WriteStatusAsync(response);
            else response.StatusCode = status;
        });

        var error = (await ScanAsync(device, Glass)).Error;

        Assert.Equal((expected, $"HTTP {status}"), (error?.Error, error?.Code));
        Assert.Equal(1, device.Count(Post));
    }

    [Fact]
    public async Task Waits_for_a_scanner_that_says_conflict_while_it_is_busy()
    {
        using var device = new ScriptedScanner(async (request, times, response) =>
        {
            if (request == Status) await WriteStatusAsync(response, state: "Processing");
            else if (request == Post && times < 3) response.StatusCode = 409;
            else if (request == Post) Created(response);
            else if (request == Next) await WriteAsync(response, Picture);
        });

        Assert.Null((await ScanAsync(device, Glass)).Error);
    }

    [Fact]
    public async Task Sees_a_jam_while_the_scanner_keeps_the_page_waiting()
    {
        using var device = new ScriptedScanner(async (request, _, response) =>
        {
            if (request == Post) Created(response);
            else if (request == Status) await WriteStatusAsync(response, "ScannerAdfJam");
            else if (request == Next) await Task.Delay(Timeout.Infinite, Cancel);
        });

        Assert.Equal(ScanError.FeederJam, (await ScanAsync(device, Feeder)).Error?.Error);
        Assert.Equal(1, device.Count(Delete));
    }

    [Fact]
    public async Task Waits_for_a_page_longer_than_the_scanner_may_be_out_of_reach()
    {
        using var device = new ScriptedScanner(async (request, _, response) =>
        {
            if (request == Post) Created(response);
            else if (request == Status) response.StatusCode = 503;
            else if (request == Next)
            {
                await Task.Delay(3 * ScanningTest.Fast.OutOfReach, Cancel);
                await WriteAsync(response, Picture);
            }
        });

        Assert.Null((await ScanAsync(device, Glass)).Error);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Never_asks_again_for_a_page_cut_on_the_way(bool stalls)
    {
        using var device = new ScriptedScanner(async (request, _, response) =>
        {
            if (request == Post) Created(response);
            else if (request == Next)
            {
                response.ContentLength64 = 1000;
                await WriteAsync(response, Picture);
                await response.OutputStream.FlushAsync(Cancel);
                if (stalls) await Task.Delay(Timeout.Infinite, Cancel);
                else response.Abort();
            }
        });

        Assert.Equal(ScanError.ContactLost, (await ScanAsync(device, Glass)).Error?.Error);
        Assert.Equal(1, device.Count(Next));
    }

    /// <summary>.NET would ask again by itself, and get the page after the lost one.</summary>
    [Fact]
    public async Task Never_asks_again_when_the_connection_closes_without_an_answer()
    {
        using var device = new ScriptedScanner(async (request, times, response) =>
        {
            if (request == Post) Created(response);
            else if (request == Status) await WriteStatusAsync(response, job: "Processing");
            else if (request == Next && times == 2) response.Abort();
            else if (request == Next) await WriteAsync(response, Picture);
        });

        var (pages, error) = await ScanAsync(device, Feeder);

        Assert.Equal((1, ScanError.ContactLost), (pages.Count, error?.Error));
        Assert.Equal(2, device.Count(Next));
    }

    [Fact]
    public async Task Keeps_a_page_that_arrives_just_after_a_jam()
    {
        using var device = new ScriptedScanner(async (request, times, response) =>
        {
            if (request == Post) Created(response);
            else if (request == Status) await WriteStatusAsync(response, "ScannerAdfJam", "Processing");
            else if (request == Next && times == 1)
            {
                await Task.Delay(ScanningTest.Fast.Grace / 2, Cancel);
                await WriteAsync(response, Picture);
            }
            else response.StatusCode = 503;
        });

        var (pages, error) = await ScanAsync(device, Feeder);

        Assert.Equal((1, ScanError.FeederJam), (pages.Count, error?.Error));
    }

    [Fact]
    public async Task Waits_for_a_page_while_the_scanner_refuses_a_second_connection()
    {
        using var device = new ScriptedScanner(async (request, _, response) =>
        {
            if (request == Post) Created(response);
            else if (request == Status) response.Abort();
            else if (request == Next)
            {
                await Task.Delay(3 * ScanningTest.Fast.OutOfReach, Cancel);
                await WriteAsync(response, Picture);
            }
        });

        Assert.Null((await ScanAsync(device, Glass)).Error);
    }

    [Fact]
    public async Task Sees_a_scan_of_the_glass_stopped_on_the_device()
    {
        using var device = new ScriptedScanner(async (request, _, response) =>
        {
            if (request == Post) Created(response);
            else if (request == Status) await WriteStatusAsync(response, "ScannerAdfEmpty", "Canceled");
            else if (request == Next) await Task.Delay(Timeout.Infinite, Cancel);
        });

        Assert.Equal(ScanError.StoppedOnDevice, (await ScanAsync(device, Glass)).Error?.Error);
    }

    [Theory]
    [InlineData(null, ScanError.SheetsLeft)]
    [InlineData("Processing", ScanError.SheetsLeft)]
    [InlineData("Completed", null)]
    public async Task Does_not_forget_the_sheets_left_in_the_feeder(string? job, ScanError? expected)
    {
        using var device = new ScriptedScanner(async (request, times, response) =>
        {
            if (request == Post) Created(response);
            else if (request == Status) await WriteStatusAsync(response, job: job);
            else if (request == Next && times == 1) await WriteAsync(response, Picture);
            else response.StatusCode = 404;
        });

        var (pages, error) = await ScanAsync(device, Feeder);

        Assert.Equal((1, expected), (pages.Count, error?.Error));
    }

    [Fact]
    public async Task Waits_for_a_first_page_that_is_not_ready()
    {
        using var device = new ScriptedScanner(async (request, times, response) =>
        {
            if (request == Post) Created(response);
            else if (request == Status) await WriteStatusAsync(response, job: "Processing");
            else if (request == Next && times == 1) response.StatusCode = 404;
            else if (request == Next) await WriteAsync(response, Picture);
        });

        Assert.Null((await ScanAsync(device, Glass)).Error);
    }

    [Fact]
    public async Task Stops_a_scan_that_starts_while_the_user_cancels()
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        using var device = new ScriptedScanner(async (request, _, response) =>
        {
            if (request != Post) return;
            await stop.CancelAsync();
            await Task.Delay(200, Cancel);
            Created(response);
        });
        using var scanner = new EsclScanner(device.Address, ScanningTest.Fast);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (var _ in scanner.ScanAsync(Glass, stop.Token)) Assert.Fail("No page was expected.");
        });

        Assert.Equal((0, 1), (device.Count(Next), device.Count(Delete)));
    }

    [Theory]
    [InlineData("Pending", 1)]
    [InlineData("Processing", 0)]
    public async Task Stops_only_a_waiting_scan_when_the_user_leaves_a_start_without_answer(string job, int stops)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        using var device = new ScriptedScanner(async (request, times, response) =>
        {
            if (request == Status) await WriteStatusAsync(response, job: times == 1 ? null : job);
            if (request != Post) return;
            await stop.CancelAsync();
            await Task.Delay(Timeout.Infinite, Cancel);
        });
        using var scanner = new EsclScanner(device.Address, ScanningTest.Fast with { Stop = TimeSpan.FromMilliseconds(500) });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (var _ in scanner.ScanAsync(Feeder, stop.Token)) Assert.Fail("No page was expected.");
        });

        Assert.Equal((1, stops), (device.Count(Post), device.Count(Delete)));
    }

    [Fact]
    public async Task Stops_a_waiting_scan_when_the_user_leaves_during_the_explanation()
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        using var device = new ScriptedScanner(async (request, times, response) =>
        {
            if (request == Post) response.Abort();
            else if (request == Status && times == 2) { await WriteStatusAsync(response); await stop.CancelAsync(); }
            else if (request == Status) await WriteStatusAsync(response, job: times == 1 ? null : "Pending");
        });
        using var scanner = new EsclScanner(device.Address, ScanningTest.Fast);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (var _ in scanner.ScanAsync(Feeder, stop.Token)) Assert.Fail("No page was expected.");
        });

        Assert.Equal(1, device.Count(Delete));
    }

    [Theory]
    [InlineData("Processing", "ScannerAdfLoaded", ScanError.NotStarted, 0)]
    [InlineData("Processing", "ScannerAdfEmpty", ScanError.NotStarted, 0)]
    [InlineData("Pending", "ScannerAdfLoaded", ScanError.NotStarted, 1)]
    [InlineData(null, "ScannerAdfMispick", ScanError.FeederMisfeed, 0)]
    [InlineData(null, "ScannerAdfEmpty", ScanError.FeederEmpty, 0)]
    public async Task Waits_a_moment_for_the_scanner_to_say_what_happened(string? job, string feeder, ScanError expected, int stops)
    {
        using var device = new ScriptedScanner(async (request, times, response) =>
        {
            if (request == Post) response.Abort();
            else if (request == Status) await (times <= 3 ? WriteStatusAsync(response) : WriteStatusAsync(response, feeder, job));
        });

        Assert.Equal(expected, (await ScanAsync(device, Feeder)).Error?.Error);
        Assert.Equal((1, stops), (device.Count(Post), device.Count(Delete)));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(40, 0)]
    [InlineData(null, 0)]
    public async Task Stops_only_a_scan_as_old_as_its_own_request(int? age, int stops)
    {
        using var device = new ScriptedScanner(async (request, times, response) =>
        {
            if (request == Post) response.Abort();
            else if (request == Status) await WriteStatusAsync(response, job: times == 1 ? null : "Pending", age: age);
        });

        Assert.Equal(ScanError.NotStarted, (await ScanAsync(device, Feeder)).Error?.Error);
        Assert.Equal(stops, device.Count(Delete));
    }

    /// <summary>An HP OfficeJet 5740 counts so.</summary>
    [Theory]
    [InlineData(0, 1)]
    [InlineData(40, 0)]
    public async Task Understands_an_age_in_sixtieths_of_a_second(int older, int stops)
    {
        var asked = 0L;
        using var device = new ScriptedScanner(async (request, times, response) =>
        {
            if (request == Post) { asked = Stopwatch.GetTimestamp(); response.Abort(); }
            else if (request == Status) await WriteStatusAsync(response, job: times == 1 ? null : "Pending", age: (int)((older + Stopwatch.GetElapsedTime(asked).TotalSeconds) * 60));
        });

        Assert.Equal(ScanError.NotStarted, (await ScanAsync(device, Feeder)).Error?.Error);
        Assert.Equal(stops, device.Count(Delete));
    }

    [Fact]
    public async Task Leaves_alone_a_scan_that_starts_while_its_age_is_read()
    {
        using var device = new ScriptedScanner(async (request, times, response) =>
        {
            if (request == Post) response.Abort();
            else if (request == Status) await WriteStatusAsync(response, job: times switch { 1 => null, <= 3 => "Pending", _ => "Processing" });
        });

        await ScanAsync(device, Feeder);
        Assert.Equal(0, device.Count(Delete));
    }

    [Fact]
    public async Task Stops_no_scan_when_a_second_one_appears_while_the_age_is_read()
    {
        using var device = new ScriptedScanner(async (request, times, response) =>
        {
            if (request == Post) response.Abort();
            else if (request == Status) await WriteStatusAsync(response, job: times == 1 ? null : "Pending", others: times <= 3 ? 0 : 1);
        });

        await ScanAsync(device, Feeder);
        Assert.True(device.Count(Status) >= 4);
        Assert.Equal(0, device.Count(Delete));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    public async Task Reads_the_age_again_after_a_reading_that_failed(int failed)
    {
        using var device = new ScriptedScanner(async (request, times, response) =>
        {
            if (request == Post) response.Abort();
            else if (request == Status && times == failed) response.StatusCode = 503;
            else if (request == Status) await WriteStatusAsync(response, job: times == 1 ? null : "Pending");
        });

        await ScanAsync(device, Feeder);
        Assert.Equal(1, device.Count(Delete));
    }

    [Fact]
    public async Task A_scan_listed_after_the_problem_that_holds_it_is_stopped_too()
    {
        using var device = new ScriptedScanner(async (request, times, response) =>
        {
            if (request == Post) response.Abort();
            else if (request == Status) await WriteStatusAsync(response, times == 1 ? "ScannerAdfLoaded" : "ScannerAdfMispick", times <= 4 ? null : "Pending");
        });

        Assert.Equal(ScanError.FeederMisfeed, (await ScanAsync(device, Feeder)).Error?.Error);
        Assert.Equal(1, device.Count(Delete));
    }

    [Theory]
    [InlineData((int)HttpStatusCode.Created, null)]
    [InlineData((int)HttpStatusCode.OK, "/eSCL/ScanJobs/7")]
    [InlineData((int)HttpStatusCode.Created, "/eSCL/ScanJobs/..")]
    [InlineData((int)HttpStatusCode.Created, "/eSCL/ScanJobs/%2E%2E")]
    [InlineData((int)HttpStatusCode.Created, "/eSCL/ScanJobs/7?delete=all")]
    public async Task Refuses_a_start_without_a_scan(int status, string? location)
    {
        using var device = new ScriptedScanner((_, _, response) =>
        {
            response.StatusCode = status;
            if (location is not null) response.Headers["Location"] = location;
            return Task.CompletedTask;
        });

        Assert.Equal(ScanError.Failed, (await ScanAsync(device, Glass)).Error?.Error);
        Assert.Equal(1, device.Count(Post));
    }

    private static async Task<(IReadOnlyList<ScannedPage> Pages, ScanException? Error)> ScanAsync(ScriptedScanner device, ScanTicket ticket)
    {
        using var scanner = new EsclScanner(device.Address, ScanningTest.Fast);
        return await ScanningTest.ScanAsync(scanner, ticket);
    }
}
