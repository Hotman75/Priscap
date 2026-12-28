using System.Net;
using Lextm.SharpSnmpLib;

namespace PrinterApp.Snmp.Tests;

public sealed class SnmpReaderTests
{
    private const string Column = "1.3.6.1.2.1.43.11.1.1.9";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(null)]
    [InlineData(VersionCode.V1)]
    [InlineData(VersionCode.V2)]
    public async Task A_column_is_read_whatever_the_version(VersionCode? version)
    {
        using var device = new SnmpResponder { OnlyVersion = version }.With(Column + ".1.1", 42).With(Column + ".1.2", "Black\0").With("1.3.6.1.2.1.43.12.1.1.4.1.1", "after");
        var rows = await ReadAsync(device);
        Assert.Equal(["1.1", "1.2"], rows.Select(r => r.Key));
        Assert.Equal((42, "Black"), (rows[0].Value.Number, rows[1].Value.Text));
    }

    [Fact]
    public async Task The_end_of_all_values_ends_the_column()
    {
        using var device = new SnmpResponder().With(Column + ".1.1", 42);
        Assert.Single(await ReadAsync(device));
    }

    [Fact]
    public async Task A_neighbour_column_whose_number_starts_the_same_is_not_mixed_in()
    {
        using var device = new SnmpResponder().With(Column + "0.1.1", 42);
        Assert.Empty(await ReadAsync(device));
    }

    [Fact]
    public async Task A_lost_question_is_asked_again()
    {
        using var device = new SnmpResponder { Lost = 1 }.With(Column + ".1.1", 42);
        Assert.Single(await ReadAsync(device));
    }

    [Fact]
    public async Task Bytes_that_are_not_an_answer_are_ignored()
    {
        using var device = new SnmpResponder { Noise = [0x30, 0x82, 0xFF, 0xFF, 1, 2, 3] }.With(Column + ".1.1", 42);
        Assert.Single(await ReadAsync(device));
    }

    [Fact]
    public async Task A_device_that_turns_in_circles_or_never_ends_is_left()
    {
        using var circles = new SnmpResponder { TurnsInCircles = true }.With(Column + ".1.1", 42);
        Assert.Single(await ReadAsync(circles));

        using var endless = new SnmpResponder();
        for (var i = 1; i <= 100; i++) endless.With($"{Column}.1.{i}", i);
        Assert.Equal(64, (await ReadAsync(endless)).Count);
    }

    [Theory]
    [InlineData(VersionCode.V1, false)]
    [InlineData(VersionCode.V2, false)]
    [InlineData(VersionCode.V1, true)]
    public async Task Several_columns_are_read_together_even_when_one_is_shorter_or_missing(VersionCode version, bool oneAtATime)
    {
        using var device = new SnmpResponder { OnlyVersion = version, TakesOneAtATime = oneAtATime }
            .With("1.3.6.1.4.1", 1).With("1.3.6.1.4.2.1", 10).With("1.3.6.1.4.2.2", 20).With("1.3.6.1.4.4.2", 40);
        using var reader = new SnmpReader(IPAddress.Loopback, device.Options);
        var columns = await reader.ReadColumnsAsync(["1.3.6.1.4.2", "1.3.6.1.4.3", "1.3.6.1.4.4"], Cancel);
        Assert.Equal(["1=10 2=20", "", "2=40"], columns.Select(c => string.Join(' ', c.Select(r => $"{r.Key}={r.Value.Number}"))));
        Assert.True(reader.HasAnswered);
    }

    [Fact]
    public void The_options_do_not_show_the_community() =>
        Assert.DoesNotContain("secret", new SnmpOptions { Community = "secret" }.ToString(), StringComparison.Ordinal);

    [Fact]
    public async Task Silence_is_told_after_three_questions()
    {
        using var device = new SnmpResponder { Lost = int.MaxValue };
        await Assert.ThrowsAsync<SnmpException>(() => ReadAsync(device));
        Assert.Equal(3, device.Questions);
    }

    [Fact]
    public async Task A_cancelled_reading_is_not_told_as_silence()
    {
        using var device = new SnmpResponder { Lost = int.MaxValue };
        using var stop = new CancellationTokenSource(50);
        using var reader = new SnmpReader(IPAddress.Loopback, device.Options);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => reader.ReadColumnAsync(Column, stop.Token));
    }

    private static async Task<IReadOnlyList<KeyValuePair<string, SnmpValue>>> ReadAsync(SnmpResponder device)
    {
        using var reader = new SnmpReader(IPAddress.Loopback, device.Options);
        return await reader.ReadColumnAsync(Column, Cancel);
    }
}
