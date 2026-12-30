namespace PrinterApp.Editing;

/// <summary>What the next undo, or redo, is about.</summary>
public enum EditKind
{
    Add,
    Move,
    Turn,
    Delete,
    Crop,
    Straighten,

    /// <summary>Straightened and cropped as a look at the pages proposed.</summary>
    Tidy,

    /// <summary>Some of the text of a page was written again.</summary>
    Correct,
}
