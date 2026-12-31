namespace PrinterApp.WebPages.Html;

/// <summary>From where to where a column goes, in CSS pixels of the page.</summary>
internal readonly record struct Reach(double Start, double End)
{
    public double Width => End - Start;
}
