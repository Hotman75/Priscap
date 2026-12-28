using PrinterApp.Storage.Files;

namespace PrinterApp.App.Printers;

/// <summary>The printer the user works with. Losing this choice is not serious: the first printer takes its place.</summary>
public sealed class SelectedPrinter
{
    private const int FormatVersion = 1;

    private readonly VersionedJsonFile<Choice> _file;
    private readonly Action<Exception> _report;

    public Guid? Id { get; private set; }

    public SelectedPrinter(DataFolder folder, Action<Exception> report)
    {
        _report = report;
        _file = new(folder.PathOf("selected-printer.json"), FormatVersion, report);
        Id = _file.Read()?.Printer;
    }

    public void Choose(Guid? printer)
    {
        if (printer == Id) return;
        Id = printer;
        try
        {
            _file.Write(new(printer));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _report(ex);
        }
    }

    internal sealed record Choice(Guid? Printer);
}
