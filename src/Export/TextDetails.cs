namespace PrinterApp.Export;

/// <summary>What a web page and a book say about themselves.</summary>
/// <param name="Language">A language tag, such as "fr" or "fr-FR".</param>
public sealed record TextDetails(string Title, string Language);
