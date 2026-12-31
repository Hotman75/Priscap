using System.Text;
using PrinterApp.WebPages.Pixels;

namespace PrinterApp.WebPages.Letters;

/// <summary>Words that follow each other on a line, in the same zone.</summary>
internal sealed class Segment
{
    /// <summary>In sizes of the letters: how far those such as p go under the others.</summary>
    private const double Below = 0.2;

    public Segment(IReadOnlyList<SeenWord> words)
    {
        Words = words;
        Box = Box.Around(words.Select(w => w.Box));
        Color = Shade.Median([.. words.Select(w => w.Ink.Color)]);
        Length = words.Sum(w => w.Text.Length);
        var text = new StringBuilder();
        foreach (var word in words) text.Append(word.Text).Append(word.IsFollowedBySpace ? " " : "");
        Text = text.ToString().TrimEnd();
    }

    public IReadOnlyList<SeenWord> Words { get; }

    public string Text { get; }

    /// <summary>With the dot that stands before it, for a place that is not a list.</summary>
    public string MarkedText => Dot is null ? Text : $"{Words[0].Sign} {Text}";

    /// <summary>In letters.</summary>
    public int Length { get; }

    public Box Box { get; }

    public Shade Color { get; }

    public object? Zone => Words[0].Zone;

    public double? Dot => Words[0].Dot;

    /// <summary>Set once all the segments of the page are known.</summary>
    public Look Look { get; set; } = new(WebFont.Installed[0], 0, false);

    /// <summary>Where the letters stand.</summary>
    public double Foot => Figures.Median(Words.Select(w => w.Box.Bottom - (w.Text.IndexOfAny(['g', 'j', 'p', 'q', 'y', ',', ';']) >= 0 ? Below * Look.Size : 0)));
}

/// <param name="Size">In CSS pixels.</param>
internal sealed record Look(WebFont Font, double Size, bool IsBold, bool IsItalic = false);
