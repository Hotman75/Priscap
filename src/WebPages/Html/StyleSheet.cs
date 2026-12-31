using System.Globalization;
using PrinterApp.WebPages.Pixels;

namespace PrinterApp.WebPages.Html;

/// <summary>The classes and the colors that the whole file shares: what looks the same is written once.</summary>
internal sealed class StyleSheet
{
    private readonly Dictionary<string, string> _classes = [];
    private readonly List<(Shade Shade, string Name)> _colors = [];

    public string Rules => string.Join('\n', _classes.Select(c => $".{c.Key}{{{c.Value}}}"));

    /// <summary>Two colors that are nearly the same are the same one, measured twice.</summary>
    public string Color(Shade shade)
    {
        if (shade.Lowest > 246) return "#fff";
        if (_colors.Find(c => c.Shade.Apart(shade) < 16).Name is { } known) return known;
        var name = Exact(shade);
        _colors.Add((shade, name));
        return name;
    }

    public static string Exact(Shade shade) =>
        string.Create(CultureInfo.InvariantCulture, $"#{(int)Math.Round(shade.Red):x2}{(int)Math.Round(shade.Green):x2}{(int)Math.Round(shade.Blue):x2}");

    /// <param name="name">What the class is for. A number is added when another style has it.</param>
    /// <param name="styles">Those without a value are left out.</param>
    /// <returns>Null when no style is left.</returns>
    public string? Class(string name, params ReadOnlySpan<(string Name, string? Value)> styles)
    {
        List<string> kept = [];
        foreach (var (style, value) in styles)
            if (value is not (null or "" or "0px")) kept.Add($"{style}:{value}");
        if (kept.Count == 0) return null;
        var rule = string.Join(';', kept);
        var unique = name;
        for (var i = 2; _classes.TryGetValue(unique, out var other) && other != rule; i++) unique = string.Create(CultureInfo.InvariantCulture, $"{name}-{i}");
        _classes[unique] = rule;
        return unique;
    }
}
