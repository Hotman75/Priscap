using PrinterApp.Documents;
using PrinterApp.Imaging;
using PrinterApp.Imaging.Ink;
using PrinterApp.Layout;

namespace PrinterApp.App.Printing;

/// <summary>Estimates how much ink or toner the chosen saving holds back on one sheet of a print.</summary>
/// <param name="drawing">Shared with the previews, so that no more large pictures are in memory at once than without an estimate.</param>
internal sealed class InkGainReader(SemaphoreSlim drawing) : IDisposable
{
    /// <summary>A side with less ink than this is blank: a share of it would mean nothing.</summary>
    private const double Blank = 0.0001;

    /// <summary>Never more than one estimate at a time: the previews keep a turn for themselves.</summary>
    private readonly SemaphoreSlim _measuring = new(1);

    /// <returns>Null when nothing is saved with these settings, when the sheet is blank or cannot be drawn, or when there is no such sheet.</returns>
    public int? PercentOf(IOpenDocument document, PlannedPrint print, int sheet, CancellationToken cancellationToken)
    {
        var (format, sheets, saving) = (print.Plan.Format, print.Plan.Sheets, print.Recipe.InkSaving);
        if (saving == InkSaving.None || sheet < 0 || sheet >= sheets.Count) return null;
        var pixels = print.Recipe.Color.IsGray ? PixelFormat.Gray8 : PixelFormat.Rgb24;

        _measuring.Wait(cancellationToken);
        try
        {
            drawing.Wait(cancellationToken);
            try
            {
                return Measure(document, format, sheets[sheet], saving, pixels, cancellationToken);
            }
            finally
            {
                drawing.Release();
            }
        }
        catch (DocumentException)
        {
            // A damaged page: the preview says so.
            return null;
        }
        finally
        {
            _measuring.Release();
        }
    }

    public void Dispose() => _measuring.Dispose();

    private static int? Measure(IOpenDocument document, SheetFormat format, PrintedSheet sheet, InkSaving saving, PixelFormat pixels, CancellationToken cancellationToken)
    {
        var (before, after) = InkGain.Of(document, format, sheet.Front, saving, pixels, cancellationToken);
        if (sheet.Back is { Pages.Count: > 0 } back)
        {
            var other = InkGain.Of(document, format, back, saving, pixels, cancellationToken);
            (before, after) = (before + other.Before, after + other.After);
        }
        return before < Blank ? null : (int)Math.Round(Math.Clamp(1 - after / before, 0, 1) * 100);
    }
}
