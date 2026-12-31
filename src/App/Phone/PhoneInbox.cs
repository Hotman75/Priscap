using System.Globalization;
using PrinterApp.App.Documents;
using PrinterApp.App.Work;
using PrinterApp.Bridge.Content;
using PrinterApp.Bridge.Contract;
using PrinterApp.Documents;
using PrinterApp.Phone;

namespace PrinterApp.App.Phone;

/// <summary>Keeps what the phone sent until the user prints or deletes it. Safe to call from several threads.</summary>
internal sealed class PhoneInbox(PrivateFolder folder, IPictureConverter pictures, ContentStore content)
{
    /// <summary>As many as can be printed in one go.</summary>
    private const int MostFiles = DocumentsService.MostJoined;

    private const long MostBytes = 1L << 30;

    private readonly Lock _gate = new();
    private readonly List<Kept> _files = [];
    private int _arriving, _lastNumber;

    /// <summary>Raised from any thread, without any lock.</summary>
    public event Action? Changed;

    public IReadOnlyList<ReceivedFile> Files
    {
        get { lock (_gate) return [.. _files.Select(f => f.Shown)]; }
    }

    public int Arriving
    {
        get { lock (_gate) return _arriving; }
    }

    public async Task<PhoneReceipt> ReceiveAsync(string name, Stream sent, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_files.Count + _arriving >= MostFiles || _files.Sum(f => f.Shown.Size) >= MostBytes) return PhoneReceipt.Full;
            _arriving++;
        }
        string? place = null;
        var isKept = false;
        try
        {
            Changed?.Invoke();
            place = folder.PathOf(Interlocked.Increment(ref _lastNumber).ToString(CultureInfo.InvariantCulture));
            Directory.CreateDirectory(place);
            var path = Path.Combine(place, NameOf(name));
            await using (var file = File.Create(path)) await sent.CopyToAsync(file, cancellationToken);
            var receipt = await Task.Run(() => Keep(path, cancellationToken), cancellationToken);
            isKept = receipt == PhoneReceipt.Kept;
            return receipt;
        }
        catch (Exception ex) when (WorkFailures.IsDiskFull(ex))
        {
            return PhoneReceipt.Full;
        }
        finally
        {
            if (!isKept && place is not null) folder.Erase(place);
            lock (_gate) _arriving--;
            Changed?.Invoke();
        }
    }

    public void Remove(string id)
    {
        Kept? gone;
        lock (_gate)
        {
            gone = _files.Find(f => f.Shown.Id == id);
            if (gone is null) return;
            _files.Remove(gone);
        }
        Withdraw(gone);
        folder.Erase(Path.GetDirectoryName(gone.Path)!);
        Changed?.Invoke();
    }

    /// <summary>Forgets the files, which stay on the disk until the app closes: whoever takes them opens them.</summary>
    /// <param name="most">The first ones only: the others wait here.</param>
    /// <param name="keep">Called for each file while it is still here: there is no moment when nobody holds it.</param>
    public IReadOnlyList<T> Take<T>(int most, Func<string, T> keep)
    {
        List<Kept> taken;
        T[] kept;
        lock (_gate)
        {
            taken = [.. _files.Take(most)];
            kept = [.. taken.Select(f => keep(f.Path))];
            _files.RemoveRange(0, taken.Count);
        }
        taken.ForEach(Withdraw);
        if (taken.Count > 0) Changed?.Invoke();
        return kept;
    }

    private PhoneReceipt Keep(string path, CancellationToken cancellationToken)
    {
        ReceivedDocument read;
        try
        {
            if (SystemPictures.KindOf(path) == SystemPicture.Heic)
            {
                // Converted beside the photo first: whatever its name is, this one is another.
                var converted = path + ".tmp";
                if (!pictures.TryConvert(path, converted)) return PhoneReceipt.Unsupported;
                File.Delete(path);
                path = Path.ChangeExtension(path, ".jpg");
                File.Move(converted, path);
            }
            read = ReceivedDocument.Read(path, cancellationToken);
        }
        catch (DocumentException ex)
        {
            return ex.Error == DocumentError.UnsupportedFormat ? PhoneReceipt.Unsupported : PhoneReceipt.Damaged;
        }
        var picture = read.Picture is { } drawn ? content.Publish(new("image/jpeg", () => new MemoryStream(drawn, writable: false))) : null;
        var shown = new ReceivedFile(Guid.NewGuid().ToString("N"), Path.GetFileName(path), read.Pages, new FileInfo(path).Length, picture);
        lock (_gate) _files.Add(new(shown, path));
        return PhoneReceipt.Kept;
    }

    private void Withdraw(Kept file)
    {
        if (file.Shown.Picture is { } address) content.Withdraw(address);
    }

    /// <summary>The name given by the phone, without anything that could lead elsewhere.</summary>
    private static string NameOf(string given)
    {
        var extension = Path.GetExtension(given);
        if (extension.Length is < 2 or > 6 || !extension.Skip(1).All(char.IsAsciiLetterOrDigit)) extension = "";
        return (FileNames.Clean(given, extension) ?? "1") + extension.ToLowerInvariant();
    }

    private sealed record Kept(ReceivedFile Shown, string Path);
}
