namespace PrinterApp.Documents;

/// <summary>As the reader sees the page, its own rotation applied. In points: 72 per inch.</summary>
public readonly record struct PageSize(double Width, double Height);
