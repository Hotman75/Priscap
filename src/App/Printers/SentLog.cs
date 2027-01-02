using PrinterApp.Bridge.Contract;
using PrinterApp.Devices.Settings;
using PrinterApp.Storage.Files;

namespace PrinterApp.App.Printers;

/// <summary>What was sent to each printer to change something in it, over the last days. It stays on this machine.</summary>
internal sealed class SentLog
{
    private const int FormatVersion = 1;

    /// <summary>Far more than anybody sends by hand.</summary>
    private const int Most = 100;

    private static readonly TimeSpan Kept = TimeSpan.FromDays(7);

    /// <summary>Beyond this, the clock of the computer was wrong when it was written.</summary>
    private static readonly TimeSpan Ahead = TimeSpan.FromDays(1);

    private readonly Lock _gate = new();
    private readonly VersionedJsonFile<Dictionary<Guid, List<SentRecord>>> _file;
    private readonly TimeProvider _clock;
    private readonly Func<Guid, bool> _isKept;
    private readonly Action<Exception> _report;
    private readonly List<Action<Dictionary<Guid, List<SentRecord>>>> _removals = [];
    private Dictionary<Guid, List<SentRecord>> _sent = [];

    /// <param name="isKept">False for a printer that was removed: nothing of it is written down.</param>
    public SentLog(DataFolder folder, TimeProvider clock, Func<Guid, bool> isKept, Action<Exception> report)
    {
        (_clock, _isKept, _report) = (clock, isKept, report);
        _file = new(folder.PathOf("sent-actions.json"), FormatVersion, report);
        Load();
    }

    /// <returns>The latest first.</returns>
    public SentActions Of(Guid printer)
    {
        lock (_gate)
        {
            RetryReading();
            return new([.. Recent(_sent.GetValueOrDefault(printer) ?? []).Select(r => new SentAction(r.At.ToUnixTimeMilliseconds(), r.Kind, r.Colors, r.Minutes, r.Sound, r.Language, r.Result))]);
        }
    }

    /// <summary>Adds it, or replaces what was written of the same action. A log that cannot be saved stops nothing.</summary>
    public void Put(Guid printer, SentRecord record) => Change(sent =>
    {
        // Asked here, under the lock: the printer may be removed at the same time.
        if (_isKept(printer)) sent[printer] = [.. (sent.GetValueOrDefault(printer) ?? []).Where(r => r.Id != record.Id), record];
    });

    public void Forget(Guid printer) => Remove(sent => sent.Remove(printer));

    /// <summary>Leaves out the printers that were removed, and what is too old.</summary>
    public void KeepOnly(IReadOnlyCollection<Guid> printers) => Remove(sent =>
    {
        foreach (var gone in sent.Keys.Except(printers).ToList()) sent.Remove(gone);
    });

    private void Remove(Action<Dictionary<Guid, List<SentRecord>>> removal)
    {
        lock (_gate)
        {
            Change(removal);
            // To do again on what the file holds, once it can be read.
            if (_file.IsUnread) _removals.Add(removal);
        }
    }

    private void Change(Action<Dictionary<Guid, List<SentRecord>>> change)
    {
        lock (_gate)
        {
            RetryReading();
            var changed = new Dictionary<Guid, List<SentRecord>>(_sent);
            change(changed);
            changed = changed.Select(p => (p.Key, Value: Recent(p.Value).ToList())).Where(p => p.Value.Count > 0).ToDictionary(p => p.Key, p => p.Value);
            if (IsSame(changed, _sent)) return;
            _sent = changed;
            Save();
        }
    }

    private void Save()
    {
        // What cannot be read now may be fine: it is not written over.
        if (_file.IsUnread) return;
        try
        {
            _file.Write(_sent);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _report(ex);
        }
    }

    private static bool IsSame(Dictionary<Guid, List<SentRecord>> one, Dictionary<Guid, List<SentRecord>> other) =>
        one.Count == other.Count && one.All(p => other.TryGetValue(p.Key, out var records) && p.Value.SequenceEqual(records));

    private IEnumerable<SentRecord> Recent(IEnumerable<SentRecord> records)
    {
        var now = _clock.GetUtcNow();
        return records.Where(r => r.At >= now - Kept && r.At <= now + Ahead).OrderByDescending(r => r.At).Take(Most);
    }

    /// <summary>A setting says what it was set to.</summary>
    private static bool IsWhole(SentRecord record) => record.Kind switch
    {
        SentActionKind.Sleep => record.Minutes is not null,
        SentActionKind.KeySound => record.Sound is { } sound && Enum.IsDefined(sound),
        SentActionKind.ScreenLanguage => LanguageCode.Read(record.Language) is not null,
        _ => Enum.IsDefined(record.Kind),
    };

    // A damaged file may hold anything.
    private void Load() => _sent = (_file.Read() ?? []).Where(p => p.Value is not null).ToDictionary(
        p => p.Key,
        p => p.Value.Where(r => r is { Colors: not null } && IsWhole(r) && Enum.IsDefined(r.Result)).ToList());

    /// <summary>The file may have been locked at the start: what was written down since then is added to it.</summary>
    private void RetryReading()
    {
        if (!_file.IsUnread) return;
        var since = _sent;
        Load();
        if (!_file.IsUnread)
        {
            foreach (var removal in _removals) removal(_sent);
        }
        foreach (var (printer, records) in since) _sent[printer] = [.. (_sent.GetValueOrDefault(printer) ?? []).Where(r => records.All(s => s.Id != r.Id)), .. records];
        if (_file.IsUnread) return;
        if (since.Count > 0 || _removals.Count > 0) Save();
        _removals.Clear();
    }
}

/// <param name="Id">The same as long as it is about the same action.</param>
internal sealed record SentRecord(Guid Id, DateTimeOffset At, SentActionKind Kind, IReadOnlyList<string> Colors, SentResult Result)
{
    /// <summary>The delay that was asked for.</summary>
    public int? Minutes { get; init; }

    /// <summary>The level that was asked for.</summary>
    public KeySoundLevel? Sound { get; init; }

    /// <summary>The code of the language that was asked for.</summary>
    public string? Language { get; init; }
}
