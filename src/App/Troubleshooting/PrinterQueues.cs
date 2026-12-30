using PrinterApp.App.Printers;
using PrinterApp.Devices.Queues;
using PrinterApp.Devices.Registry;
using PrinterApp.Discovery.Probing;

namespace PrinterApp.App.Troubleshooting;

/// <param name="IsAstray">It sends its documents to an address where nobody answers, while the printer is elsewhere.</param>
internal sealed record PrinterQueue(SystemPrinter Queue, bool IsAstray);

/// <summary>Tells which queues of the system lead to a printer. When in doubt, a queue is left out: a repair must never touch the documents of another printer.</summary>
internal sealed class PrinterQueues(IPrintQueues queues, DeviceNetwork network, PrintersService printers)
{
    /// <summary>Shorter, a model is only the name of a brand.</summary>
    private const int ShortestModel = 5;

    private enum Place { Here, Elsewhere, Nowhere }

    /// <exception cref="PrintQueueException">The system did not tell.</exception>
    public async Task<IReadOnlyList<PrinterQueue>> OfAsync(RegisteredPrinter printer, CancellationToken cancellationToken)
    {
        var chosen = await ChooseAsync(printer, await SystemWork.RunAsync(queues.Read, cancellationToken), cancellationToken);
        // Only theirs: a queue of another printer that cannot be read must not hide these.
        return chosen.Count == 0 ? [] : await SystemWork.RunAsync(
            () => chosen.ConvertAll(q => q with { Queue = q.Queue with { Documents = queues.ReadDocuments(q.Queue.Name) } }), cancellationToken);
    }

    private async Task<List<PrinterQueue>> ChooseAsync(RegisteredPrinter printer, IReadOnlyList<SystemPrinter> all, CancellationToken cancellationToken)
    {
        var here = printer.Hosts.Select(Plain).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var direct = all.Where(queue => queue.Hosts.Any(host => here.Contains(Plain(host)))).ToList();
        if (direct.Count > 0) return direct.ConvertAll(queue => new PrinterQueue(queue, false));

        if (printer.Identity.Model is not { Length: >= ShortestModel } model || !model.Any(char.IsAsciiDigit) || !IsOnly(printer, model)) return [];
        // What a queue of another computer leads to is not known here, and its documents may be those of anybody.
        var named = all.Where(queue => !queue.IsElsewhere).Where(queue => ModelName.IsIn(queue.Name, model) || ModelName.IsIn(queue.Driver, model)).ToList();
        var found = new List<PrinterQueue>();
        var isAlone = true;
        foreach (var queue in named.Where(queue => queue.Hosts.Count > 0))
        {
            var place = await PlaceOfAsync(queue.Hosts, printer, cancellationToken);
            isAlone &= place == Place.Here;
            if (place != Place.Elsewhere) found.Add(new(queue, place == Place.Nowhere));
        }
        // Nothing tells where such a queue leads, but its model: with two of them, or a twin elsewhere, it may be another printer.
        if (isAlone && named.Where(queue => queue.Hosts.Count == 0).ToList() is [var only]) found.Add(new(only, false));
        return found;
    }

    private bool IsOnly(RegisteredPrinter printer, string model) =>
        !printers.Current.Printers.Any(other => other.Id != printer.Id.ToString() && string.Equals(other.Model, model, StringComparison.OrdinalIgnoreCase));

    /// <summary>Whoever answers at another address, that queue leads somewhere: to another printer of the same model, perhaps.</summary>
    private async Task<Place> PlaceOfAsync(IEnumerable<string> hosts, RegisteredPrinter printer, CancellationToken cancellationToken)
    {
        var place = Place.Nowhere;
        foreach (var host in hosts)
        {
            try
            {
                await foreach (var sighting in network.Probe(new(host)).FindAsync(cancellationToken))
                {
                    if (sighting.Addresses.Any(printer.Addresses.Contains)) return Place.Here;
                    place = Place.Elsewhere;
                }
            }
            catch (DiscoveryException ex)
            {
                if (ex.Error is not (DiscoveryError.NoAnswer or DiscoveryError.NameNotFound)) place = Place.Elsewhere;
            }
        }
        return place;
    }

    private static string Plain(string host)
    {
        const string Local = ".local";
        var plain = host.Trim('[', ']').TrimEnd('.');
        return plain.EndsWith(Local, StringComparison.OrdinalIgnoreCase) ? plain[..^Local.Length] : plain;
    }
}
