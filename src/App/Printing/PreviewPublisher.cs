using PrinterApp.App.Documents;
using PrinterApp.Bridge.Content;
using PrinterApp.Bridge.Contract;
using PrinterApp.Bridge.Messaging;
using PrinterApp.Imaging;
using PrinterApp.Imaging.Ink;
using PrinterApp.Layout;

namespace PrinterApp.App.Printing;

/// <summary>Gives each side of a print an address. The picture is only drawn when the interface asks for it.</summary>
internal sealed class PreviewPublisher : IDisposable
{
    /// <summary>Enough to fill a tall screen, whatever the size of the paper.</summary>
    private const int LongestSide = 1700;
    private const double MostDotsPerInch = 300;
    private const int JpegQuality = 88;

    /// <summary>A long document must not take the whole processor.</summary>
    private readonly SemaphoreSlim _drawing = new(2);
    private readonly Lock _gate = new();
    private readonly Dictionary<string, Published> _published = [];
    private long _lastTurn;
    private readonly ContentStore _content;
    private readonly DocumentShelf _shelf;

    public PreviewPublisher(ContentStore content, DocumentShelf shelf)
    {
        _content = content;
        _shelf = shelf;
        shelf.Removed += id => Withdraw(id);
    }

    /// <summary>To call when a preview is asked for: the last one asked wins, whichever is ready first.</summary>
    public long TakeTurn() => Interlocked.Increment(ref _lastTurn);

    /// <summary>Replaces the previous preview of the document, whose addresses stop working.</summary>
    /// <exception cref="BridgeException">A later preview is already there, or the document was closed.</exception>
    public IReadOnlyList<PreviewSheet> Publish(string documentId, long turn, PlannedPrint print)
    {
        var (format, sheets) = (print.Plan.Format, print.Plan.Sheets);
        var pixels = print.Recipe.Color.IsGray ? PixelFormat.Gray8 : PixelFormat.Rgb24;
        var addresses = new List<string>();
        var preview = sheets.Select(sheet => new PreviewSheet(Address(sheet.Front), sheet.Back is { Pages.Count: > 0 } back ? Address(back) : null, IsSideways(sheet.Front))).ToList();
        if (!Replace(documentId, new(turn, addresses))) throw new BridgeException(BridgeErrorCodes.Canceled);
        // Closed while this was being prepared: nobody would withdraw it.
        if (!_shelf.Holds(documentId))
        {
            Withdraw(documentId);
            throw new BridgeException(BridgeErrorCodes.DocumentGone);
        }
        return preview;

        string Address(SheetSide side)
        {
            var address = _content.Publish(new("image/jpeg", () => Draw(documentId, turn, format, side, pixels, print.Recipe.InkSaving)));
            addresses.Add(address);
            return address;
        }
    }

    public void Dispose() => _drawing.Dispose();

    /// <returns>False when a later preview is there: this one is withdrawn instead.</returns>
    private bool Replace(string documentId, Published next)
    {
        Published? dropped;
        lock (_gate)
        {
            if (_published.TryGetValue(documentId, out dropped) && dropped.Turn > next.Turn) dropped = next;
            else _published[documentId] = next;
        }
        dropped?.Addresses.ForEach(address => _content.Withdraw(address));
        return dropped != next;
    }

    private void Withdraw(string documentId)
    {
        Published? dropped;
        lock (_gate) _published.Remove(documentId, out dropped);
        dropped?.Addresses.ForEach(address => _content.Withdraw(address));
    }

    private MemoryStream Draw(string documentId, long turn, SheetFormat format, SheetSide side, PixelFormat pixels, InkSaving saving)
    {
        _drawing.Wait();
        try
        {
            // Replaced while it waited for its turn: nobody looks at it any more.
            if (!IsCurrent(documentId, turn)) throw new BridgeException(BridgeErrorCodes.Canceled);
            using var loan = _shelf.Borrow(documentId);
            var resolution = Math.Min(MostDotsPerInch, LongestSide * SheetFormat.PointsPerInch / Math.Max(format.Width, format.Height));
            var image = new SideDrawer(loan.Document, format, side, saving).Draw(resolution, pixels);
            var picture = new MemoryStream();
            JpegEncoder.Encode(image, new((int)Math.Round(resolution), JpegQuality), picture);
            picture.Position = 0;
            return picture;
        }
        finally
        {
            _drawing.Release();
        }
    }

    private bool IsCurrent(string documentId, long turn)
    {
        lock (_gate) return _published.TryGetValue(documentId, out var published) && published.Turn == turn;
    }

    private static bool IsSideways(SheetSide side) =>
        side.Pages is [var first, ..] && Math.Abs(first.ToSheet.M12) > Math.Abs(first.ToSheet.M11);

    private sealed record Published(long Turn, List<string> Addresses);
}
