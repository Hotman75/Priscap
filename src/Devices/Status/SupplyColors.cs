namespace PrinterApp.Devices.Status;

internal static class SupplyColors
{
    private static readonly string[] ThreeColors = ["#00FFFF", "#FF00FF", "#FFFF00"];

    /// <param name="text">"#00FFFF#FF00FF#FFFF00", "#000000", or "none".</param>
    public static IReadOnlyList<string> FromHex(string? text) =>
        [.. (text ?? "").Split('#').Select(c => c.Trim()).Where(c => c.Length == 6 && c.All(char.IsAsciiHexDigit)).Select(c => $"#{c.ToUpperInvariant()}").Take(8)];

    /// <param name="name">The name of a colorant in the standard tables.</param>
    public static IReadOnlyList<string> FromName(string? name) => name?.Trim().ToLowerInvariant().Replace(' ', '-') switch
    {
        "black" or "matte-black" or "photo-black" => ["#000000"],
        "cyan" => ["#00FFFF"],
        "magenta" => ["#FF00FF"],
        "yellow" => ["#FFFF00"],
        "light-cyan" => ["#80FFFF"],
        "light-magenta" => ["#FF80FF"],
        "gray" or "grey" => ["#808080"],
        "light-gray" or "light-grey" => ["#C0C0C0"],
        "red" => ["#FF0000"],
        "green" => ["#00FF00"],
        "blue" => ["#0000FF"],
        "multi-color" or "multi-colour" or "tri-color" or "tri-colour" or "color" => ThreeColors,
        _ => [],
    };
}
