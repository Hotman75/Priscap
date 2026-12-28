namespace PrinterApp.Export;

/// <param name="Bytes">Of the file. When it does not fit, the smallest that could be reached.</param>
/// <param name="Fits">False when nothing was written: the size that was asked for is out of reach.</param>
/// <param name="PagesDrawn">How many pages became pictures: their text can no longer be selected.</param>
/// <param name="LosesPassword">Some pages come from a file locked by a password, and this one opens without any.</param>
public sealed record PdfExportResult(long Bytes, bool Fits, int PagesDrawn, bool LosesPassword);
