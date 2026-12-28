using System.Text.RegularExpressions;
using PrinterApp.Recorder.Privacy;

namespace PrinterApp.Recorder.Tests;

/// <summary>
/// What the invented values of the committed recordings look like. Only for them, as the values that
/// were replaced are no longer known: a real value may have the same shape, so a recorder must not use it.
/// </summary>
internal static partial class FictitiousShape
{
    [GeneratedRegex("^XX0+[0-9]*$")]
    private static partial Regex Serial();

    [GeneratedRegex("^00000000-?0000-?4000-?8000-?[0-9a-f]{12}$", RegexOptions.IgnoreCase)]
    private static partial Regex Uuid();

    [GeneratedRegex("^02([:-]?)00(\\1[0-9a-f]{2}){4}$", RegexOptions.IgnoreCase)]
    private static partial Regex Mac();

    [GeneratedRegex("^000[0-9a-f]{3}$", RegexOptions.IgnoreCase)]
    private static partial Regex MacEnd();

    [GeneratedRegex("^0+[0-9a-f]{1,3}$", RegexOptions.IgnoreCase)]
    private static partial Regex Rank();

    [GeneratedRegex(@"^host[0-9]+(?:\.local)?$")]
    private static partial Regex Host();

    public static bool Is(PrivateKind kind, string value) => kind switch
    {
        PrivateKind.Serial => Serial().IsMatch(value),
        PrivateKind.Uuid => Uuid().IsMatch(value),
        PrivateKind.Mac => Mac().IsMatch(value) || value.StartsWith("00000000", StringComparison.Ordinal), // the end of an invented UUID or cartridge
        PrivateKind.MacEnd => MacEnd().IsMatch(value),
        PrivateKind.NetworkName => value == "Test-Network",
        PrivateKind.State => value.All(c => c is '0' or ','),
        PrivateKind.Host => Host().IsMatch(value),
        PrivateKind.Text => value is "<unknown>" || Rank().IsMatch(value),
        _ => Rank().IsMatch(value),
    };
}
