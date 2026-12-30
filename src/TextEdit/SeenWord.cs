namespace PrinterApp.TextEdit;

/// <summary>A word of the line as it is on the page.</summary>
/// <param name="Ink">Its own ink and nothing around, with an empty edge of <see cref="Edge"/> pixels.</param>
/// <param name="Box">Its ink, in the strip.</param>
internal sealed record SeenWord(string Text, Mask Ink, InkBox Box)
{
    public const int Edge = 4;

    private const float Inked = 0.4f;

    /// <param name="look">Where to look, up to its neighbors.</param>
    /// <param name="read">Where the word was read.</param>
    public static SeenWord? Find(string text, Mask strip, (int Left, int Right) look, (int From, int To) read, (int Top, int Bottom) rows)
    {
        var part = new Mask(Math.Max(1, look.Right - look.Left), Math.Max(1, rows.Bottom - rows.Top));
        for (var y = 0; y < part.Height; y++) for (var x = 0; x < part.Width; x++) part[x, y] = strip.Or0(look.Left + x, rows.Top + y);
        DropNeighbors(part, read.From - look.Left, read.To - look.Left);
        if (part.FindInk(Inked, 0, part.Width) is not { Width: >= 2, Height: >= 2 } box) return null;
        var ink = new Mask(box.Width + 2 * Edge, box.Height + 2 * Edge);
        for (var y = 0; y < ink.Height; y++) for (var x = 0; x < ink.Width; x++) ink[x, y] = part.Or0(box.Left + x - Edge, box.Top + y - Edge);
        return new(text, ink, new(look.Left + box.Left, rows.Top + box.Top, look.Left + box.Right, rows.Top + box.Bottom));
    }

    /// <summary>A slanted letter leans over the next word: what enters by a side and stands outside of the word is not its own.</summary>
    private static void DropNeighbors(Mask part, int from, int to)
    {
        var seen = new bool[part.Width * part.Height];
        var stack = new Stack<(int X, int Y)>();
        var piece = new List<(int X, int Y)>();
        for (var row = 0; row < part.Height; row++)
        {
            foreach (var side in (ReadOnlySpan<int>)[0, part.Width - 1])
            {
                piece.Clear();
                Reach(side, row);
                while (stack.TryPop(out var at))
                {
                    piece.Add(at);
                    for (var dy = -1; dy <= 1; dy++) for (var dx = -1; dx <= 1; dx++) Reach(at.X + dx, at.Y + dy);
                }
                if (piece.Count == 0) continue;
                var middle = piece.Average(p => p.X);
                if (middle >= from && middle <= to) continue;
                foreach (var (x, y) in piece) part[x, y] = 0;
            }
        }

        void Reach(int x, int y)
        {
            // Its soft edge goes with it.
            if (part.Or0(x, y) < 0.05f || seen[y * part.Width + x]) return;
            seen[y * part.Width + x] = true;
            stack.Push((x, y));
        }
    }
}
