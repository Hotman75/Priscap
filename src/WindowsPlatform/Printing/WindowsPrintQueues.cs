using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using PrinterApp.Devices.Queues;
using PrinterApp.WindowsPlatform.Printing.Spooler;

namespace PrinterApp.WindowsPlatform.Printing;

/// <summary>The print queues of Windows. Any user reads them; changing a queue may take the rights of an administrator.</summary>
[SupportedOSPlatform("windows")]
public sealed unsafe class WindowsPrintQueues : IPrintQueues
{
    private const uint MostJobs = 500;

    /// <summary>The list may grow between the moment its size is asked and the one it is read.</summary>
    private const int Attempts = 5;

    private delegate bool Fill(byte* buffer, uint size, out uint needed, out uint count);

    public IReadOnlyList<SystemPrinter> Read()
    {
        var found = new List<(string Name, string Driver, string Port, bool IsElsewhere, uint Status, uint Attributes)>();
        fixed (byte* buffer = Load((byte* b, uint size, out uint needed, out uint n) =>
            SpoolerApi.EnumPrinters(SpoolerApi.EveryPrinter, null, SpoolerApi.PrinterDetails, b, size, out needed, out n), out var count))
        {
            var printers = (PrinterInfo*)buffer;
            for (var i = 0; i < count; i++)
                found.Add((Text(printers[i].PrinterName), Text(printers[i].DriverName), Text(printers[i].PortName), printers[i].ServerName is not null, printers[i].Status, printers[i].Attributes));
        }
        return [.. found.Select(q => new SystemPrinter(q.Name, q.Driver, q.IsElsewhere ? [] : InstalledPrinterHosts.OfPorts(q.Port),
            (q.Status & SpoolerApi.StatusPaused) != 0, (q.Attributes & SpoolerApi.WorkOffline) != 0, []) { IsElsewhere = q.IsElsewhere })];
    }

    public void SetPaused(string queue, bool isPaused) => With(queue, SpoolerApi.Administer, printer =>
        SpoolerApi.SetPrinter(printer, 0, null, isPaused ? SpoolerApi.Pause : SpoolerApi.Resume));

    public void SetMarkedOffline(string queue, bool isOffline) => With(queue, SpoolerApi.Administer, printer =>
    {
        // Windows only takes the whole description: it goes back as it was read, but for this one flag.
        fixed (byte* buffer = Load((byte* b, uint size, out uint needed, out uint n) =>
        {
            n = 1;
            return SpoolerApi.GetPrinter(printer, SpoolerApi.PrinterDetails, b, size, out needed);
        }, out _))
        {
            var info = (PrinterInfo*)buffer;
            info->Attributes = isOffline ? info->Attributes | SpoolerApi.WorkOffline : info->Attributes & ~SpoolerApi.WorkOffline;
            // Left out, the rights stay as they are.
            info->SecurityDescriptor = 0;
            return SpoolerApi.SetPrinter(printer, SpoolerApi.PrinterDetails, buffer, 0);
        }
    });

    public void Delete(string queue, int document) => With(queue, SpoolerApi.Use, printer =>
        SpoolerApi.SetJob(printer, (uint)document, 0, null, SpoolerApi.DeleteJob));

    public IReadOnlyList<QueuedDocument> ReadDocuments(string queue)
    {
        var documents = new List<QueuedDocument>();
        With(queue, SpoolerApi.Use, printer =>
        {
            fixed (byte* buffer = Load((byte* b, uint size, out uint needed, out uint n) =>
                SpoolerApi.EnumJobs(printer, 0, MostJobs, SpoolerApi.JobSummary, b, size, out needed, out n), out var count))
            {
                var jobs = (JobInfo*)buffer;
                for (var i = 0; i < count; i++) documents.Add(new((int)jobs[i].JobId, Text(jobs[i].Document), JobStatus.Of(jobs[i].Status), Moment(jobs[i].Submitted)));
            }
            return true;
        });
        return documents;
    }

    private static void With(string queue, uint access, Func<nint, bool> work)
    {
        if (!SpoolerApi.OpenPrinter(queue, out var printer, new PrinterDefaults { Access = access })) throw Failure();
        try
        {
            if (!work(printer)) throw Failure();
        }
        finally
        {
            _ = SpoolerApi.ClosePrinter(printer);
        }
    }

    /// <summary>Windows writes in it where its own texts are: it must not move, even between two uses.</summary>
    private static byte[] Load(Fill fill, out uint count)
    {
        byte[] buffer = [];
        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            fixed (byte* start = buffer)
            {
                if (fill(start, (uint)buffer.Length, out var needed, out count)) return buffer;
                if (Marshal.GetLastPInvokeError() != SpoolerApi.BufferTooSmall) throw Failure();
                buffer = GC.AllocateUninitializedArray<byte>((int)needed, pinned: true);
            }
        }
        throw new PrintQueueException(PrintQueueProblem.Other);
    }

    /// <summary>Its parts one after the other (year, month, day of the week, day, hour, minute, second, millisecond), whether they make a true date or not.</summary>
    private static long Moment(ushort* parts) =>
        ((((((parts[0] * 12L) + parts[1]) * 31 + parts[3]) * 24 + parts[4]) * 60 + parts[5]) * 60 + parts[6]) * 1000 + parts[7];

    private static string Text(char* text) => text is null ? "" : new string(text);

    /// <summary>To call right after the function that failed.</summary>
    private static PrintQueueException Failure()
    {
        var error = Marshal.GetLastPInvokeError();
        return new(error switch
        {
            SpoolerApi.AccessDenied => PrintQueueProblem.Refused,
            SpoolerApi.ServiceStopped or SpoolerApi.EndpointGone => PrintQueueProblem.ServiceStopped,
            _ => PrintQueueProblem.Other,
        }, new Win32Exception(error));
    }
}
