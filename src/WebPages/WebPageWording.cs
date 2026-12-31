namespace PrinterApp.WebPages;

/// <summary>The few words of a web page that are not on the paper: a screen reader says them.</summary>
/// <param name="UnreadText">For the picture of a text that could not be read.</param>
/// <param name="UnnamedField">For a place to fill in that has no text next to it.</param>
public sealed record WebPageWording(string UnreadText, string UnnamedField)
{
    public static WebPageWording English { get; } = new("Text that could not be read", "Field");

    public static WebPageWording French { get; } = new("Texte qui n’a pas pu être lu", "Champ");

    /// <summary>In the language of the page, as a screen reader says all of it with the same voice. In English for those not known.</summary>
    /// <param name="language">A tag, for instance "fr-FR".</param>
    public static WebPageWording For(string language)
    {
        ArgumentNullException.ThrowIfNull(language);
        return language.Split('-')[0].Equals("fr", StringComparison.OrdinalIgnoreCase) ? French : English;
    }
}
