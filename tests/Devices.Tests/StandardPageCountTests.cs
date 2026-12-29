using PrinterApp.Devices.Usage;
using PrinterApp.Snmp.Tests;

namespace PrinterApp.Devices.Tests;

/// <summary>The number of pages, as the standard table of any printer tells it.</summary>
public sealed class StandardPageCountTests
{
    private const string Pages = "1.3.6.1.2.1.43.10.2.1.4.1", Unit = "1.3.6.1.2.1.43.10.2.1.3.1";

    [Fact]
    public async Task A_single_counter_of_printed_sides_is_a_number_of_pages()
    {
        using var responder = new SnmpResponder().With($"{Pages}.1", 1234).With($"{Unit}.1", 7);
        Assert.Equal(new PageCount(1234, PageCounter.Impressions), await ReadAsync(responder));
    }

    [Fact]
    public async Task Several_counters_or_another_unit_may_not_be_pages()
    {
        using var two = new SnmpResponder().With($"{Pages}.1", 1000).With($"{Pages}.2", 234).With($"{Unit}.1", 7).With($"{Unit}.2", 7);
        using var other = new SnmpResponder().With($"{Pages}.1", 1234).With($"{Unit}.1", 8);
        using var untold = new SnmpResponder().With($"{Pages}.1", 1234);
        foreach (var responder in new[] { two, other, untold }) Assert.Equal(new PageCount(1234, PageCounter.Standard), await ReadAsync(responder));
    }

    private static async Task<PageCount?> ReadAsync(SnmpResponder responder) =>
        (await new PrinterUsageReader("127.0.0.1", "A printer", [], snmp: responder.Options).ReadAsync(TestContext.Current.CancellationToken)).Pages;
}
