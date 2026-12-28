using System.Collections;

namespace PrinterApp.Layout;

/// <summary>The sheets of every copy, without a list as long as the pile of paper.</summary>
internal sealed class RepeatedSheets(IReadOnlyList<PrintedSheet> sheets, int copies, bool collated) : IReadOnlyList<PrintedSheet>
{
    public int Count { get; } = checked(sheets.Count * copies);

    public PrintedSheet this[int index]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count);
            return sheets[collated ? index % sheets.Count : index / copies];
        }
    }

    public IEnumerator<PrintedSheet> GetEnumerator()
    {
        for (var i = 0; i < Count; i++) yield return this[i];
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
