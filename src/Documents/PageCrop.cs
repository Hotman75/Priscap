namespace PrinterApp.Documents;

/// <summary>The part of a page that is kept, in fractions of the page as it is seen.</summary>
public readonly record struct PageCrop(double Left, double Top, double Width, double Height);
