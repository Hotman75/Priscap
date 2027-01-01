using PrinterApp.Storage.Files;

namespace PrinterApp.App.DevicePages;

/// <summary>The certificate the user accepted for the page of each printer, by its fingerprint.</summary>
public sealed class TrustedCertificates
{
    private const int FormatVersion = 1;

    private readonly Lock _gate = new();
    private readonly VersionedJsonFile<Dictionary<Guid, string>> _file;
    private readonly Action<Exception> _report;
    private Dictionary<Guid, string> _fingerprints;

    public TrustedCertificates(DataFolder folder, Action<Exception> report)
    {
        _report = report;
        _file = new(folder.PathOf("trusted-certificates.json"), FormatVersion, report);
        _fingerprints = _file.Read() ?? [];
    }

    public string? Of(Guid printer)
    {
        lock (_gate) return _fingerprints.GetValueOrDefault(printer);
    }

    /// <param name="fingerprint">Null to trust none.</param>
    /// <exception cref="IOException">It could not be saved: nothing changed.</exception>
    public void Set(Guid printer, string? fingerprint)
    {
        lock (_gate)
        {
            RetryReading();
            if (_file.IsUnread) throw new IOException("The accepted certificates cannot be read.");
            var changed = new Dictionary<Guid, string>(_fingerprints);
            if (fingerprint is not null) changed[printer] = fingerprint;
            else if (!changed.Remove(printer)) return;
            _file.Write(changed);
            _fingerprints = changed;
        }
    }

    /// <summary>For a printer that was removed: if it cannot be written now, the next start does it.</summary>
    public void Forget(Guid printer)
    {
        try
        {
            Set(printer, null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _report(ex);
        }
    }

    /// <summary>Leaves out the printers that were removed.</summary>
    public void KeepOnly(IEnumerable<Guid> printers)
    {
        lock (_gate)
            foreach (var gone in _fingerprints.Keys.Except(printers).ToList()) Forget(gone);
    }

    /// <summary>The file may have been locked at the start: writing without its content would lose it.</summary>
    private void RetryReading()
    {
        if (!_file.IsUnread) return;
        foreach (var (printer, fingerprint) in _file.Read() ?? []) _fingerprints.TryAdd(printer, fingerprint);
    }
}
