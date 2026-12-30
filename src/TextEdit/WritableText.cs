using System.Text;

namespace PrinterApp.TextEdit;

/// <summary>Letters are drawn one after the other, from left to right: scripts whose letters join or combine would come out wrong.</summary>
public static class WritableText
{
    public const int LongestText = 200;

    public static bool IsWritable(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text.Length <= LongestText && text.IsNormalized(NormalizationForm.FormC) && text.EnumerateRunes().All(IsWritable);
    }

    private static bool IsWritable(Rune rune) => !Rune.IsControl(rune) && rune.Value switch
    {
        < 0x0300 => true,
        < 0x0370 => false,
        < 0x0590 => true,
        // Hebrew, Arabic, the scripts of India and of South-East Asia.
        < 0x10A0 => false,
        >= 0x1780 and < 0x1800 => false,
        >= 0x200B and <= 0x200F or >= 0x202A and <= 0x202E or >= 0x2066 and <= 0x2069 => false,
        >= 0xFB1D and < 0xFE00 or >= 0xFE00 and <= 0xFE0F or >= 0xFE70 and <= 0xFEFF => false,
        _ => rune.IsBmp,
    };
}
