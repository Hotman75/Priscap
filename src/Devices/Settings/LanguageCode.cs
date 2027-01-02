using System.Text.RegularExpressions;

namespace PrinterApp.Devices.Settings;

/// <summary>The code of a language, as printers write it: "fr", "zh-TW". Only <see cref="Read"/> makes one.</summary>
public readonly partial record struct LanguageCode
{
    private readonly string? _text;

    private LanguageCode(string text) => _text = text;

    /// <summary>Null for anything that is not such a code.</summary>
    public static LanguageCode? Read(string? text) => text is not null && Form().IsMatch(text) ? new(text) : null;

    public override string ToString() => _text ?? "";

    [GeneratedRegex(@"\A[a-z]{2,3}(-[A-Za-z]{4})?(-[A-Za-z]{2})?\z", RegexOptions.CultureInvariant)]
    private static partial Regex Form();
}
