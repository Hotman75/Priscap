using PrinterApp.WebPages.Letters;
using PrinterApp.WebPages.Pixels;
using PrinterApp.WebPages.Plan;

namespace PrinterApp.WebPages.Html;

/// <summary>What the writers of a page need to know about it.</summary>
/// <param name="Ink">The color of most of its text.</param>
/// <param name="HeadingSizes">The largest first.</param>
/// <param name="Bands">At its top and at its bottom.</param>
internal sealed record PageContext(PagePlan Plan, string Ink, IReadOnlyList<double> HeadingSizes, IReadOnlyList<Block> Bands, StyleSheet Styles, ElementIds Ids, WebPageWording Wording)
{
    /// <summary>Compared with the text of the page: letters that are larger are those of a heading.</summary>
    private const double Large = 1.1;

    private const int LongestHeading = 3;

    public Look Text => Plan.Text;

    public static PageContext Of(PagePlan plan, IReadOnlyList<Block> bands, StyleSheet styles, ElementIds ids, WebPageWording wording)
    {
        var all = plan.Blocks.SelectMany(Inside).ToArray();
        var texts = all.SelectMany(b => b switch
        {
            Passage passage => [(passage.Look, passage.Color)],
            Listing list => list.Items.Select(i => (i.Look, i.Color)),
            Table table => table.Rows.SelectMany(r => r).Where(c => c.Look is not null).Select(c => (c.Look!, c.Color!.Value)),
            _ => Enumerable.Empty<(Look Look, Shade Color)>(),
        });
        // Light letters are over a color.
        Shade[] inks = [.. texts.Where(t => t.Item1.Size == plan.Text.Size && t.Item2.Highest < 140).Select(t => t.Item2)];
        var ink = styles.Color(inks.Length > 0 ? Shade.Median(inks) : new(20, 20, 20));
        double[] sizes = [.. all.OfType<Passage>().Where(p => IsHeading(p, plan.Text)).Select(p => p.Look.Size).Distinct().OrderDescending()];
        return new(plan, ink, sizes, bands, styles, ids, wording);
    }

    /// <returns>From 1 to 3. Zero for a text that is not a heading.</returns>
    public int HeadingLevel(Passage passage) => IsHeading(passage, Text) ? Math.Clamp(HeadingSizes.TakeWhile(s => s > passage.Look.Size).Count() + 1, 1, 3) : 0;

    /// <returns>Null for the color of the page itself.</returns>
    public string? ColorOf(Shade shade) => Styles.Color(shade) is var color && color == Ink ? null : color;

    /// <returns>Null for the size of the page itself.</returns>
    public string? SizeOf(Look look) => look.Size == Text.Size ? null : $"{Element.Number(look.Size, "0.#")}px";

    public string? FamilyOf(Look look) => look.Font.Families == Text.Font.Families ? null : look.Font.Families;

    public string? BackgroundOf(Surface surface) => surface switch
    {
        { Gradient: { } g } => $"linear-gradient(to {(g.IsUpright ? "bottom" : "right")},{StyleSheet.Exact(g.From)},{StyleSheet.Exact(g.To)})",
        { Color: { } color } => Styles.Color(color),
        _ => null,
    };

    /// <summary>The blocks of a page, whatever they are in.</summary>
    public static IEnumerable<Block> Inside(Block block) => (block switch
    {
        Area area => area.Content,
        Pile pile => pile.Content,
        Row row => row.Content,
        Ruled ruled => [ruled.Content],
        _ => (IReadOnlyList<Block>)[],
    }).SelectMany(Inside).Prepend(block);

    private static bool IsHeading(Passage passage, Look text) => passage.Lines.Count <= LongestHeading && passage.Look.Size > text.Size * Large;
}
