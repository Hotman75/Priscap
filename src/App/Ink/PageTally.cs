using PrinterApp.Devices.Usage;

namespace PrinterApp.App.Ink;

/// <summary>Adds the pages of one reading after another, across a counter that changes or goes back to zero.</summary>
internal sealed class PageTally
{
    private LevelReading? _last;

    /// <summary>Printed since the first reading, as far as they were seen.</summary>
    public long Pages { get; private set; }

    /// <summary>How many times pages may have been missed.</summary>
    public int Breaks { get; private set; }

    /// <summary>Whether the last reading counted pages: the sum of the standard counters may be in any unit.</summary>
    public bool IsCounted => _last is { Counter: not PageCounter.Standard };

    public void Note(LevelReading reading)
    {
        if (_last is { } last)
        {
            if (reading.Counter != last.Counter || reading.Pages < last.Pages) Breaks++;
            else if (reading.Counter != PageCounter.Standard) Pages += reading.Pages - last.Pages;
        }
        _last = reading;
    }
}
