namespace PrinterApp.Imaging.Ink;

/// <summary>How much ink or toner is held back on large filled areas. Text and thin lines always keep theirs.</summary>
public enum InkSaving
{
    None,

    /// <summary>White text on a dark background stays easy to read.</summary>
    Balanced,

    /// <summary>For pages that only have to be legible.</summary>
    Strong,
}
