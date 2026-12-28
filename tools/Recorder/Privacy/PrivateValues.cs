using System.Text.RegularExpressions;

namespace PrinterApp.Recorder.Privacy;

/// <summary>The private values of one recording, in all their forms, and what replaces each of them.</summary>
internal sealed class PrivateValues
{
    private const int Attempts = 1000, MacLength = 12;

    private readonly Dictionary<string, (PrivateKind Kind, string Fake)> _values = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _fakes = new(StringComparer.OrdinalIgnoreCase);

    /// <exception cref="PrivateDataException">A value cannot be replaced.</exception>
    public PrivateValues(IReadOnlyList<(PrivateKind Kind, string Value)> found)
    {
        var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var groups = found
            .Select(f => PrivateForms.Of(f.Kind, f.Value).Where(form => form.Form.Length > 0 && known.Add(form.Form)).ToList())
            .Where(g => g.Count > 0).ToList();
        Pattern = PrivatePattern.Create(groups.SelectMany(g => g).Select(f => (f.Kind, f.Form)));
        var rank = 0;
        foreach (var group in groups)
        {
            foreach (var (form, fake) in group.Zip(CreateFakes(group, ref rank)))
            {
                _values.Add(form.Form, (form.Kind, fake));
                _fakes.Add(fake);
                if (form.Kind == PrivateKind.Uuid) _fakes.Add(fake[^MacLength..]); // it looks like a MAC address
            }
        }
    }

    /// <summary>Matches every form of every value.</summary>
    public Regex Pattern { get; }

    /// <summary>Each private form, its category and what replaces it.</summary>
    public IReadOnlyDictionary<string, (PrivateKind Kind, string Fake)> All => _values;

    /// <summary>Whether this recording made this value. Another one that looks fictitious could be real.</summary>
    public bool Made(PrivateKind kind, string value) =>
        _fakes.Contains(value) || (kind == PrivateKind.State && value.All(c => !char.IsAsciiHexDigit(c) || c == '0'));

    /// <summary>A fictitious value that looked like a private one could not be told from a value that was forgotten.</summary>
    private List<string> CreateFakes(List<(PrivateKind Kind, string Form, FakeMaker Fake)> forms, ref int rank)
    {
        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            rank++;
            var fakes = new List<string>();
            foreach (var form in forms) fakes.Add(form.Fake(rank, attempt));
            if (!fakes.Exists(Pattern.IsMatch)) return fakes;
        }
        throw new PrivateDataException($"A value cannot be replaced: {forms[0].Kind}, {forms[0].Form.Length} characters.");
    }
}
