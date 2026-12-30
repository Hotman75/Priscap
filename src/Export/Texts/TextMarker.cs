namespace PrinterApp.Export.Texts;

/// <summary>What starts an item of a list.</summary>
/// <param name="Number">Null for a dot or a dash.</param>
/// <param name="Rest">The item itself.</param>
internal sealed record TextMarker(int? Number, string Rest)
{
    public bool IsBold { get; init; }

    private const string Dots = "•·‣▪●○–-*";

    /// <returns>Null when the text is not an item of a list.</returns>
    public static TextMarker? Of(string text)
    {
        if (text.Length > 1 && Dots.Contains(text[0], StringComparison.Ordinal) && text[1] == ' ') return new(null, text[2..].TrimStart());
        var digits = text.TakeWhile(char.IsAsciiDigit).Count();
        return digits is > 0 and < 3 && text.Length > digits + 1 && text[digits] is '.' or ')' && text[digits + 1] == ' '
            ? new(int.Parse(text.AsSpan(0, digits), System.Globalization.CultureInfo.InvariantCulture), text[(digits + 2)..].TrimStart())
            : null;
    }
}
