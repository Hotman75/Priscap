using System.Globalization;

namespace PrinterApp.Recorder.Privacy;

/// <summary>Values of the same length as the private ones, that nobody can take for real ones.</summary>
internal static class FictitiousValue
{
    private const string NetworkName = "Test-Network", Local = ".local";

    /// <param name="rank">Tells the values apart.</param>
    /// <param name="attempt">Another value for each: the first one could look like something real.</param>
    public static string Create(PrivateKind kind, string original, int rank, int attempt = 0)
    {
        var length = original.Length;
        return kind switch
        {
            PrivateKind.Serial => End($"XX{Number(rank).PadLeft(Math.Max(length - 2, 0), '0')}", length),
            PrivateKind.Uuid => $"00000000-0000-4000-8000-{rank:x12}",
            PrivateKind.Mac => $"02{rank:X10}",
            PrivateKind.MacEnd => $"{rank:X6}",
            PrivateKind.NetworkName => string.Concat(Enumerable.Range(attempt, length).Select(i => NetworkName[i % NetworkName.Length])),
            PrivateKind.State => string.Concat(original.Select(c => char.IsAsciiHexDigit(c) ? '0' : c)),
            PrivateKind.Host when original.EndsWith(Local, StringComparison.OrdinalIgnoreCase) => Host(rank, length - Local.Length) + Local,
            PrivateKind.Host => Host(rank, length),
            _ => End((original.All(char.IsAsciiDigit) ? Number(rank) : $"{rank:x}").PadLeft(length, '0'), length),
        };
    }

    private static string Host(int rank, int length)
    {
        var number = Number(rank);
        return length < number.Length + 4 ? End(number.PadLeft(length, '0'), length) : "host" + number.PadLeft(length - 4, '0');
    }

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>The last characters, when there is not enough room for all of them.</summary>
    private static string End(string text, int length) => text.Length <= length ? text : text[^length..];
}
