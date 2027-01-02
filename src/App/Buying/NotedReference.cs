using System.Text.Json.Serialization;
using PrinterApp.Bridge.Contract;

namespace PrinterApp.App.Buying;

/// <summary>A reference that the user read on a cartridge, with what it takes to show it while the printer is off.</summary>
/// <param name="WasAlone">Whether the printer had no other cartridge of these colors: it is then the same one under another name.</param>
internal sealed record NotedReference(string Name, PrinterSupplyKind Kind, IReadOnlyList<string> Colors, string Reference, DateTimeOffset At, bool WasAlone = false)
{
    [JsonIgnore]
    public PrinterSupply Supply => new(Name, Kind, Colors, null, PrinterSupplyState.Unknown);

    /// <summary>False for what a damaged file may hold.</summary>
    public static bool IsWhole(NotedReference? noted) => noted is { Name: not null, Colors: not null } && Clean(noted.Reference) == noted.Reference;

    /// <summary>What was typed, on one line. Null when nothing is left of it.</summary>
    public static string? Clean(string? typed)
    {
        var words = (typed ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(w => string.Concat(w.Where(c => !char.IsControl(c))));
        var text = string.Join(' ', words.Where(w => w.Length > 0));
        return text.Length == 0 ? null : text[..Math.Min(text.Length, Longest)].TrimEnd();
    }

    /// <summary>Far more than the references of the makers need.</summary>
    private const int Longest = 40;
}
