using System.Collections.Immutable;
using PrinterApp.Editing.Pages;

namespace PrinterApp.Editing;

/// <summary>
/// The successive lists of pages. Lists rather than reverse commands: a page is a few numbers, and going back
/// cannot give anything else than what was there.
/// </summary>
internal sealed class EditHistory(ImmutableArray<EditedPage> first)
{
    private sealed record Step(EditKind Kind, ImmutableArray<EditedPage> Pages);

    private readonly Stack<Step> _undo = [];
    private readonly Stack<Step> _redo = [];

    public ImmutableArray<EditedPage> Pages { get; private set; } = first;

    public EditKind? NextUndo => _undo.TryPeek(out var step) ? step.Kind : null;

    public EditKind? NextRedo => _redo.TryPeek(out var step) ? step.Kind : null;

    /// <summary>What an undo would show. Null when there is nothing to undo.</summary>
    public ImmutableArray<EditedPage>? Previous => _undo.TryPeek(out var step) ? step.Pages : null;

    public ImmutableArray<EditedPage>? Following => _redo.TryPeek(out var step) ? step.Pages : null;

    public void Do(EditKind kind, ImmutableArray<EditedPage> pages)
    {
        _undo.Push(new(kind, Pages));
        _redo.Clear();
        Pages = pages;
    }

    public void Undo() => Go(_undo, _redo);

    public void Redo() => Go(_redo, _undo);

    private void Go(Stack<Step> from, Stack<Step> to)
    {
        var step = from.Pop();
        to.Push(new(step.Kind, Pages));
        Pages = step.Pages;
    }
}
