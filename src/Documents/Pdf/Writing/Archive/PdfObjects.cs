using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace PrinterApp.Documents.Pdf.Writing.Archive;

/// <summary>Writes the numbered objects of a PDF one after the other, and the table that tells where each one stands.</summary>
internal sealed class PdfObjects : IDisposable
{
    /// <summary>What is written before looking whether to go on: the output may be slow.</summary>
    private const int Block = 256 * 1024;

    private readonly Stream _output;
    private readonly CancellationToken _cancellation;
    private readonly List<long> _places = [];
    private readonly IncrementalHash _hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    private long _length;

    public PdfObjects(Stream output, CancellationToken cancellation)
    {
        _output = output;
        _cancellation = cancellation;
        // The second line tells what carries files that they are not mere text.
        Write([.. "%PDF-1.7\n%"u8, 0xE2, 0xE3, 0xCF, 0xD3, (byte)'\n']);
    }

    public void Dispose() => _hash.Dispose();

    /// <summary>A number to be named before the object is written.</summary>
    public int Reserve()
    {
        _places.Add(0);
        return _places.Count;
    }

    public void Add(int number, FormattableString dictionary)
    {
        Begin(number, dictionary);
        Write("\nendobj\n");
    }

    /// <param name="dictionary">What stands between its two brackets, without the length.</param>
    public int AddStream(FormattableString dictionary, ReadOnlySpan<byte> content)
    {
        var number = Reserve();
        Begin(number, $"<< {FormattableString.Invariant(dictionary)} /Length {content.Length} >>");
        Write("\nstream\r\n");
        Write(content);
        Write("\nendstream\nendobj\n");
        return number;
    }

    /// <summary>The table and the end of the file, which is named after all that it holds.</summary>
    public void Finish(int root)
    {
        var table = _length;
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"xref\n0 {_places.Count + 1}\n0000000000 65535 f\r\n");
        foreach (var place in _places) text.Append(CultureInfo.InvariantCulture, $"{place:D10} 00000 n\r\n");
        Write(text.ToString());
        var name = Convert.ToHexString(_hash.GetCurrentHash().AsSpan(0, 16));
        Write(string.Create(CultureInfo.InvariantCulture,
            $"trailer\n<< /Size {_places.Count + 1} /Root {root} 0 R /ID [<{name}> <{name}>] >>\nstartxref\n{table}\n%%EOF\n"));
    }

    private void Begin(int number, FormattableString dictionary)
    {
        _places[number - 1] = _length;
        Write(string.Create(CultureInfo.InvariantCulture, $"{number} 0 obj\n"));
        Write(FormattableString.Invariant(dictionary));
    }

    private void Write(string text) => Write(Encoding.ASCII.GetBytes(text));

    private void Write(ReadOnlySpan<byte> content)
    {
        for (var rest = content; !rest.IsEmpty; rest = rest[Math.Min(Block, rest.Length)..])
        {
            _cancellation.ThrowIfCancellationRequested();
            _output.Write(rest[..Math.Min(Block, rest.Length)]);
        }
        _hash.AppendData(content);
        _length += content.Length;
    }
}
