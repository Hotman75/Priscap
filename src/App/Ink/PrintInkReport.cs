using PrinterApp.Bridge.Contract;

namespace PrinterApp.App.Ink;

/// <summary>What is told of the ink of the last prints. A print that could not be measured is only counted: a wrong number would be worse.</summary>
internal static class PrintInkReport
{
    /// <summary>The older ones tell nothing more.</summary>
    internal const int Most = 30;

    /// <param name="prints">The oldest first.</param>
    /// <param name="last">The last reading. Null when the printer does not count its ink.</param>
    /// <param name="isSettled">Whether the counters have stopped moving since the last print.</param>
    public static InkOfPrints Of(IReadOnlyList<PrintInk> prints, InkReading? last, bool isSettled, DateTimeOffset now)
    {
        // A print whose cleanings are not over is not yet one that could not be measured.
        bool IsUnderWay(PrintInk print) => !isSettled && !print.IsMeasured && print.IsEndKnown && now - print.At < InkCauses.Aftermath;
        var latest = prints.TakeLast(Most).Reverse().ToList();
        return new(
            last is not null,
            IsAwaited(last?.Prints, now) || latest.Any(IsUnderWay),
            latest.Count(p => !p.IsMeasured && !IsUnderWay(p)),
            [.. latest.Where(p => p.IsMeasured).Select(ToMessage).Where(p => p.Cartridges.Count > 0)]);
    }

    /// <summary>It goes on, or its counters were not read yet. Not for ever: the application may have been closed before.</summary>
    private static bool IsAwaited(OwnPrints? print, DateTimeOffset now) =>
        print is not null && (print.Ended is null || print.Pages > 0) && now - (print.Ended ?? print.Begun) < InkCauses.Aftermath;

    private static MeasuredPrint ToMessage(PrintInk print) =>
        new(print.At.ToUnixTimeMilliseconds(), print.Pages, [.. print.Cartridges.Where(c => c.Content + c.Upkeep > 0).Select(c => new PrintedShare(c.Colors, (int)Math.Round(100.0 * c.Content / (c.Content + c.Upkeep))))]);
}
