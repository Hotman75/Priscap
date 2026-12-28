using PrinterApp.Documents;
using PrinterApp.Layout;

namespace PrinterApp.Printing.Rendering;

/// <summary>What to print: an open document, and where its pages go. The caller keeps the document open and closes it.</summary>
/// <param name="Plan">For one copy, on the paper of the settings.</param>
public sealed record PrintSource(IOpenDocument Document, LayoutPlan Plan, string? Name = null)
{
    /// <summary>Without the name, which may say a lot: this text can end up in a log.</summary>
    public override string ToString() => $"{nameof(PrintSource)} of {Plan.Sheets.Count} sheets";
}
