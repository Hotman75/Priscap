using PrinterApp.App.Documents;
using PrinterApp.Ipp.Client;
using PrinterApp.Printing.Jobs;
using PrinterApp.Printing.Recipes;
using PrinterApp.Printing.Rendering;

namespace PrinterApp.App.Printing;

/// <summary>A print that is ready to leave, with what it holds until its end.</summary>
internal sealed class PrintTask(DocumentLoan document, IppClient client, PlannedPrint print, PrintTiming? timing) : IDisposable
{
    private readonly PrintSender _sender = new(client, timing);

    /// <summary>The document, and those it joins.</summary>
    public IReadOnlyList<string> DocumentIds => document.Ids;

    public string DocumentName => document.Name;

    public PrintRecipe Recipe => print.Recipe;

    /// <summary>Pages of the document, all copies included.</summary>
    public int PagesToPrint => print.PageCount * print.Recipe.Settings.Copies;

    /// <summary>Asks the printer what it would do, without printing.</summary>
    public Task<PrintCheck> CheckAsync(CancellationToken cancellationToken) => _sender.CheckAsync(print.Recipe, cancellationToken);

    public Task<PrintOutcome> RunAsync(IProgress<PrintProgress> progress, CancellationToken cancellationToken) =>
        _sender.PrintAsync(new PrintSource(document.Document, print.Plan, document.Name), print.Recipe, progress, cancellationToken);

    public void Dispose()
    {
        client.Dispose();
        document.Dispose();
    }
}
