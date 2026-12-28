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
}
