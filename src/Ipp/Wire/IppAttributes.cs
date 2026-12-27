using System.Collections;
using System.Diagnostics.CodeAnalysis;

namespace PrinterApp.Ipp.Wire;

public sealed record IppAttribute(string Name, IReadOnlyList<IppValue> Values)
{
    public override string ToString() => $"{Name}={string.Join(",", Values)}";
}

/// <summary>Attributes in the order of the message: IPP requires the first ones to be in a given order.</summary>
public sealed class IppAttributes : IEnumerable<IppAttribute>
{
    private readonly List<IppAttribute> _ordered = [];
    private readonly Dictionary<string, int> _positions = new(StringComparer.Ordinal);

    public int Count => _ordered.Count;

    /// <summary>The values of an attribute, or an empty list if it is absent.</summary>
    public IReadOnlyList<IppValue> this[string name] =>
        _positions.TryGetValue(name, out var position) ? _ordered[position].Values : [];

    public bool Contains(string name) => _positions.ContainsKey(name);

    public bool TryGetFirst(string name, [NotNullWhen(true)] out IppValue? value)
    {
        value = this[name] is [var first, ..] ? first : null;
        return value is not null;
    }

    /// <summary>Adds an attribute; a repeated name replaces the previous one, in its place.</summary>
    public IppAttributes Add(string name, params IReadOnlyList<IppValue> values)
    {
        if (values.Count == 0) throw new ArgumentException("An attribute has at least one value.", nameof(values));
        var attribute = new IppAttribute(name, values);
        if (_positions.TryGetValue(name, out var position)) _ordered[position] = attribute;
        else
        {
            _positions[name] = _ordered.Count;
            _ordered.Add(attribute);
        }
        return this;
    }

    public IEnumerator<IppAttribute> GetEnumerator() => _ordered.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
