namespace PrinterApp.PrinterSim.Imaging;

/// <summary>A line of text that an app can read, in capitals made of straight bars only: no font is needed.</summary>
internal static class TestLetters
{
    public const string Text = "THE LITTLE HILL";

    private const int Height = 100, LetterWidth = 60, Bar = 16, Gap = 18, Space = 45;

    /// <summary>Whether this point, counted from the top left of the line, is ink.</summary>
    public static bool Covers(int x, int y)
    {
        if (x < 0 || y is < 0 or >= Height) return false;
        foreach (var letter in Text)
        {
            var width = letter switch { ' ' => Space, 'I' => Bar, _ => LetterWidth };
            if (x < width) return IsInk(letter, x, y);
            x -= width + Gap;
            if (x < 0) return false;
        }
        return false;
    }

    private static bool IsInk(char letter, int x, int y)
    {
        var isMiddle = y is >= (Height - Bar) / 2 and < (Height + Bar) / 2;
        return letter switch
        {
            'I' => true,
            'T' => y < Bar || x is >= (LetterWidth - Bar) / 2 and < (LetterWidth + Bar) / 2,
            'L' => x < Bar || y >= Height - Bar,
            'H' => x < Bar || x >= LetterWidth - Bar || isMiddle,
            'E' => x < Bar || y < Bar || y >= Height - Bar || isMiddle,
            _ => false,
        };
    }
}
