using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace PrinterApp.Documents.Tests.Making;

/// <summary>Writes the few objects a test document needs.</summary>
internal sealed class PdfBuilder
{
    private readonly List<byte[]> _objects = [];
    private readonly List<string> _pages = [];

    public PdfBuilder()
    {
        Reserve(); // 1: catalog
        Reserve(); // 2: page tree
    }

    /// <summary>More entries of the catalog.</summary>
    public string Catalog { get; set; } = "";

    /// <summary>Written on the page tree, and so inherited by every page.</summary>
    public string Inherited { get; set; } = "";

    public PdfEncryption? Encryption { get; init; }

    public int Reserve()
    {
        _objects.Add([]);
        return _objects.Count;
    }

    public int Add(string body)
    {
        var number = Reserve();
        Set(number, body);
        return number;
    }

    public void Set(int number, string body) => _objects[number - 1] = Encoding.Latin1.GetBytes(body);

    public int AddStream(string entries, string content) => AddStream(entries, Encoding.Latin1.GetBytes(content));

    public int AddStream(string entries, byte[] content)
    {
        var number = Reserve();
        var data = Compress(content);
        if (Encryption is not null) data = Encryption.Apply(number, data);
        var head = string.Create(CultureInfo.InvariantCulture, $"<< {entries} /Filter /FlateDecode /Length {data.Length} >>\nstream\n");
        _objects[number - 1] = [.. Encoding.Latin1.GetBytes(head), .. data, .. "\nendstream"u8];
        return number;
    }

    /// <param name="page">The entries of the page: its boxes, its resources.</param>
    public void AddPage(string page, string content) =>
        _pages.Add($"{Add($"<< /Type /Page /Parent 2 0 R {page} /Contents {AddStream("", content)} 0 R >>")} 0 R");

    public byte[] Build()
    {
        Set(1, $"<< /Type /Catalog /Pages 2 0 R {Catalog} >>");
        Set(2, $"<< /Type /Pages /Count {_pages.Count} /Kids [{string.Join(' ', _pages)}] {Inherited} >>");
        var trailer = "";
        if (Encryption is not null) trailer = $"/Encrypt {Add(Encryption.Dictionary)} 0 R /ID [<{Encryption.Id}> <{Encryption.Id}>]";

        using var file = new MemoryStream();
        file.Write("%PDF-1.7\n%\xE2\xE3\n"u8);
        var offsets = new List<long>();
        for (var i = 0; i < _objects.Count; i++)
        {
            offsets.Add(file.Position);
            Write($"{i + 1} 0 obj\n");
            file.Write(_objects[i]);
            Write("\nendobj\n");
        }
        var table = file.Position;
        Write($"xref\n0 {_objects.Count + 1}\n0000000000 65535 f \n");
        foreach (var offset in offsets) Write($"{offset:D10} 00000 n \n");
        Write($"trailer\n<< /Size {_objects.Count + 1} /Root 1 0 R {trailer} >>\nstartxref\n{table}\n%%EOF\n");
        return file.ToArray();

        void Write(string text) => file.Write(Encoding.Latin1.GetBytes(text));
    }

    private static byte[] Compress(byte[] content)
    {
        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.SmallestSize)) zlib.Write(content);
        return compressed.ToArray();
    }
}
