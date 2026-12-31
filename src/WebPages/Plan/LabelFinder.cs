namespace PrinterApp.WebPages.Plan;

/// <summary>Gives to each place to fill in the text that names it: above a field, or after a box to tick.</summary>
internal static class LabelFinder
{
    public static List<Block> Join(List<Block> blocks)
    {
        foreach (var block in blocks.Where(b => b is Field or Tick).ToArray())
        {
            if (blocks.OfType<Passage>().FirstOrDefault(p => block is Field ? IsAbove(p.Box, block.Box) : IsAfter(p.Box, block.Box)) is not { } label) continue;
            blocks.Remove(label);
            var box = Box.Around([block.Box, label.Box]);
            blocks[blocks.IndexOf(block)] = block is Field field ? field with { Box = box, Label = label } : (Tick)block with { Box = box, Label = label };
        }
        return blocks;
    }

    private static bool IsAbove(Box label, Box field) => field.Y - label.Bottom is > -8 and < 16 && Math.Abs(label.X - field.X) < 12;

    private static bool IsAfter(Box label, Box tick) => label.X - tick.Right is > 0 and < 24 && Math.Abs(label.MiddleY - tick.MiddleY) < 12;
}
