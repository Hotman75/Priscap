namespace PrinterApp.Documents;

/// <summary>
/// Where a page comes from when nothing was drawn over it nor laid askew: it can then be written to a new file as
/// it is, its text staying text, and its picture losing nothing.
/// </summary>
/// <param name="Document">A document given by <see cref="DocumentOpener"/>.</param>
/// <param name="Page">From zero.</param>
/// <param name="Turns">Quarter turns, clockwise, from 0 to 3. Applied after the crop.</param>
/// <param name="Crop">Null for the whole page.</param>
public sealed record PageOrigin(IOpenDocument Document, int Page, int Turns = 0, PageCrop? Crop = null);
