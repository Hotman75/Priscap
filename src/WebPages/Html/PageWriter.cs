using System.Xml.Linq;
using PrinterApp.WebPages.Plan;

namespace PrinterApp.WebPages.Html;

/// <summary>Writes a page: the bands that go from side to side, and between them what is on the paper.</summary>
internal sealed class PageWriter
{
    /// <summary>The part of the width that a band covers.</summary>
    private const double Whole = 0.93;

    /// <summary>In CSS pixels, from the edge of the page to a header or a footer.</summary>
    private const double Edge = 14;

    /// <summary>In CSS pixels, under the last text of a page.</summary>
    private const double Bottom = 48;

    private readonly PagePlan _plan;
    private readonly PageContext _context;
    private readonly BlockWriter _blocks;
    private readonly Block? _header, _footer;

    private PageWriter(PagePlan plan, StyleSheet styles, ElementIds ids, WebPageWording wording, CancellationToken cancellation)
    {
        _plan = plan;
        var bands = plan.Blocks.OfType<Area>().Where(IsBand).ToArray();
        _header = bands.FirstOrDefault(b => b.Box.Y < Edge);
        _footer = bands.LastOrDefault(b => b != _header && b.Box.Bottom > plan.Sheet.Height - Edge);
        _context = PageContext.Of(plan, [.. new[] { _header, _footer }.OfType<Block>()], styles, ids, wording);
        _blocks = new(_context, cancellation);
    }

    /// <param name="isAlone">False when the file has other pages: they share its main part.</param>
    public static XElement Write(PagePlan plan, bool isAlone, StyleSheet styles, ElementIds ids, WebPageWording wording, CancellationToken cancellation) =>
        new PageWriter(plan, styles, ids, wording, cancellation).Write(isAlone);

    private XElement Write(bool isAlone)
    {
        var text = _context.Text;
        var style = _context.Styles.Class("sheet",
            ("font", $"{Element.Number(text.Size, "0.#")}px/1.35 {text.Font.Families}"),
            ("color", _context.Ink),
            ("background", _plan.Backdrop is { } backdrop ? _context.BackgroundOf(backdrop) : null));
        var main = _plan.Blocks.Where(b => b != _header && b != _footer).ToArray();
        XElement? content = main.Length == 0 ? null : Element.Of(isAlone ? "main" : "div", null, [.. WriteMain(main)]);
        if (content is not null && main.SelectMany(PageContext.Inside).Any(b => b is Field or Tick))
        {
            // That method sends nothing anywhere.
            content = Element.Of(content.Name.LocalName, null, Element.Of("form", null, Element.Attribute("method", "dialog"), content.Elements()));
        }
        var reach = ReachOf(main);
        return Element.Of(isAlone ? "body" : "section", style,
            _plan.IsRightToLeft ? Element.Attribute("dir", "rtl") : null,
            _header is null ? null : WriteBand("header", _header, reach), content, _footer is null ? null : WriteBand("footer", _footer, reach));
    }

    private bool IsBand(Block block) => block is Area or Picture && block.Box.Width > Whole * _plan.Sheet.Width;

    /// <summary>What stands between two bands keeps the margins of the paper. A band has none.</summary>
    private IEnumerable<XElement?> WriteMain(Block[] main)
    {
        var top = _header?.Box.Bottom ?? 0;
        var rest = main.Where(b => !IsBand(b)).ToList();
        var reach = ReachOf(main);
        foreach (var band in main.Where(IsBand).OrderBy(b => b.Box.Y))
        {
            var before = rest.FindAll(b => b.Box.MiddleY < band.Box.MiddleY);
            rest.RemoveAll(before.Contains);
            if (before.Count > 0) yield return WritePart(before, reach, top, band.Box.Y - before.Max(b => b.Box.Bottom));
            yield return band is Area ? WriteBand("div", band, reach) : _blocks.Write(band, null, null);
            top = band.Box.Bottom;
        }
        if (rest.Count > 0) yield return WritePart(rest, reach, top, _footer is null ? Bottom : _footer.Box.Y - rest.Max(b => b.Box.Bottom));
    }

    private XElement WritePart(List<Block> blocks, Reach reach, double top, double under) => Element.Of("div",
        _context.Styles.Class("page",
            ("padding-block", $"{Element.Pixels(Math.Max(0, blocks.Min(b => b.Box.Y) - top))} {Element.Pixels(Math.Max(0, under))}"),
            ("padding-inline", Margins(reach))),
        [.. _blocks.WriteContent(blocks, reach)]);

    private XElement WriteBand(string name, Block block, Reach reach)
    {
        var area = (Area)block;
        var (content, edges) = (area.Content.Count == 0 ? (Box?)null : Box.Around(area.Content.Select(c => c.Box)), area.Edges);
        var inside = edges.Inside(area.Box);
        var style = _context.Styles.Class("band",
            ("background", _context.BackgroundOf(area.Surface)),
            ("border-inline-start", _blocks.Edge(edges.Left)),
            ("border-top", _blocks.Edge(edges.Top)),
            ("border-inline-end", _blocks.Edge(edges.Right)),
            ("border-bottom", _blocks.Edge(edges.Bottom)),
            ("min-height", content is null ? Element.Pixels(area.Box.Height) : null),
            ("padding-block", content is { } box ? $"{Element.Pixels(Math.Max(0, box.Y - inside.Y))} {Element.Pixels(Math.Max(0, inside.Bottom - box.Bottom))}" : null),
            ("padding-inline", content is null ? null : Margins(reach)));
        return Element.Of(name, style, [.. _blocks.WriteContent(area.Content, reach)]);
    }

    /// <summary>As wide as on the paper, or as the screen when it is smaller.</summary>
    private static string Margins(Reach reach) => $"max(16px,calc((100% - {Element.Pixels(reach.Width)})/2))";

    private Reach ReachOf(IEnumerable<Block> main)
    {
        var width = _plan.Sheet.Width;
        var inside = main.Where(b => !IsBand(b)).Select(b => b.Box).ToArray();
        if (inside.Length == 0) return new(0.06 * width, 0.94 * width);
        var around = Box.Around(inside);
        return new(around.X, Math.Max(around.Right, width - around.X));
    }
}
