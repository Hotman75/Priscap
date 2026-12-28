using PrinterApp.Scanning.Escl;

namespace PrinterApp.Scanning.Tests;

public class ScanAgeTests
{
    [Theory]
    [InlineData(4, 5, 1.0, 1.1, 5.0)]
    [InlineData(4, 4, 1.0, 1.1, 4.0)]
    [InlineData(4, 6, 1.0, 1.1, 6.0)]
    [InlineData(1311, 2523, 20.0, 20.4, 42.05)]
    [InlineData(0, 60, 1.0, 1.1, 1.0)]
    [InlineData(0, 60, 1.0, 2.2, 1.0)]
    [InlineData(2, 5, 1.0, 3.1, 5.0)]
    public void Learns_the_unit_from_two_readings(int first, int second, double shortest, double longest, double expected) =>
        Assert.Equal(expected, Of(first, second, shortest, longest)?.TotalSeconds);

    [Theory]
    [InlineData(5, 4, 1.0, 1.1)]
    [InlineData(-1, 0, 1.0, 1.1)]
    [InlineData(0, 10, 1.0, 1.1)]
    [InlineData(0, 1000, 1.0, 1.1)]
    [InlineData(4, 4, 0.0, 0.1)]
    public void Knows_nothing_from_any_other_growth(int first, int second, double shortest, double longest) =>
        Assert.Null(Of(first, second, shortest, longest));

    private static TimeSpan? Of(int first, int second, double shortest, double longest) =>
        ScanAge.Of(first, second, TimeSpan.FromSeconds(shortest), TimeSpan.FromSeconds(longest));
}
