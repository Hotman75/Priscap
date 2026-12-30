namespace PrinterApp.Documents.Reading;

/// <summary>The text of a picture could not be read, for instance because the language was removed meanwhile.</summary>
public sealed class TextReadingException(string message, Exception? inner = null) : Exception(message, inner);
