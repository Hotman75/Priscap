namespace PrinterApp.App.Troubleshooting;

internal static class ModelName
{
    /// <summary>Whether a text names this model, in whole words: "M15" is not in "M1536".</summary>
    public static bool IsIn(string text, string model)
    {
        for (var at = text.IndexOf(model, StringComparison.OrdinalIgnoreCase); at >= 0; at = text.IndexOf(model, at + 1, StringComparison.OrdinalIgnoreCase))
        {
            var end = at + model.Length;
            if ((at == 0 || !char.IsLetterOrDigit(text[at - 1])) && (end == text.Length || !char.IsLetterOrDigit(text[end]))) return true;
        }
        return false;
    }
}
