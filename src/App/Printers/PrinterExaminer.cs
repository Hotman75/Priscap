using System.Runtime.ExceptionServices;
using PrinterApp.Devices.Capabilities;
using PrinterApp.Devices.Pictures;
using PrinterApp.Devices.Registry;

namespace PrinterApp.App.Printers;

/// <summary>Asks a kept printer what it can do and what it looks like. Only reads.</summary>
public sealed class PrinterExaminer(PrinterRegistry registry, PrinterPictures pictures)
{
    /// <param name="printer">Just recognized.</param>
    /// <returns>False when the printer told nothing.</returns>
    /// <exception cref="IOException">What it told could not be kept.</exception>
    public async Task<bool> ExamineAsync(RegisteredPrinter printer, CancellationToken cancellationToken)
    {
        if (printer.Hosts.FirstOrDefault() is not { } host) return false;
        var hasAnswered = false;
        Exception? failure = null;
        foreach (var source in CapabilitySources.For(host, printer.Services))
        {
            if (await source.ReadAsync(cancellationToken) is not { } reading) continue;
            hasAnswered = true;
            try
            {
                registry.SetCapabilities(printer.Id, known => known.WithReading(source.Kind, reading));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                failure = ex; // The picture can still be shown.
            }
        }
        if (await new PrinterPictureReader(host, printer.Services).ReadAsync(cancellationToken) is { } picture && registry.Find(printer.Id) is not null)
            pictures.Keep(printer.Id, picture);
        if (failure is not null) ExceptionDispatchInfo.Throw(failure);
        return hasAnswered;
    }
}
