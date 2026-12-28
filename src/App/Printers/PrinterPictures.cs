using System.Collections.Concurrent;
using PrinterApp.Bridge.Content;
using PrinterApp.Devices.Pictures;
using PrinterApp.Storage.Files;

namespace PrinterApp.App.Printers;

/// <summary>Keeps the picture each printer gave, so that it shows at once and also when the printer is off.</summary>
public sealed class PrinterPictures(DataFolder folder, ContentStore content, Action<Exception> report)
{
    private readonly string _folder = folder.PathOf("pictures");
    private readonly ConcurrentDictionary<Guid, string> _addresses = new();

    /// <returns>The internal address of the picture, or null when there is none.</returns>
    public string? AddressOf(Guid printer)
    {
        if (_addresses.TryGetValue(printer, out var known)) return known;
        try
        {
            return File.Exists(PathOf(printer)) ? Publish(printer, File.ReadAllBytes(PathOf(printer))) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            report(ex);
            return null;
        }
    }

    /// <summary>A picture that cannot be written is still shown for this session.</summary>
    public void Keep(Guid printer, ReadOnlyMemory<byte> file)
    {
        var bytes = file.ToArray();
        try
        {
            Directory.CreateDirectory(_folder);
            // Under another name first: a file cut short would replace a good one.
            var temporary = $"{PathOf(printer)}.tmp";
            File.WriteAllBytes(temporary, bytes);
            File.Move(temporary, PathOf(printer), overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            report(ex);
        }
        if (_addresses.TryRemove(printer, out var old)) content.Withdraw(old);
        Publish(printer, bytes);
    }

    public void Forget(Guid printer)
    {
        if (_addresses.TryRemove(printer, out var address)) content.Withdraw(address);
        try
        {
            File.Delete(PathOf(printer));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            report(ex);
        }
    }

    private string PathOf(Guid printer) => Path.Combine(_folder, $"{printer:N}.png");

    /// <returns>Null when the file is not a picture: it may have been cut short.</returns>
    private string? Publish(Guid printer, byte[] file)
    {
        if (PngHeader.Read(file) is null) return null;
        var address = content.Publish(new("image/png", () => new MemoryStream(file, writable: false)));
        if (_addresses.TryAdd(printer, address)) return address;
        content.Withdraw(address);
        return _addresses.GetValueOrDefault(printer);
    }
}
