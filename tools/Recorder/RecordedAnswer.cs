using System.Xml;
using PrinterApp.Ipp.Wire;
using PrinterApp.Recorder.Privacy;
using PrinterApp.Recorder.Reading;
using PrinterApp.Recorder.Usage;

namespace PrinterApp.Recorder;

/// <summary>An answer, what was read in it, and its anonymous content if it may be written.</summary>
internal sealed class RecordedAnswer
{
    public RecordedAnswer(Answer source)
    {
        (Source, Problem) = (source, source.Problem);
        if (source.Body is null) return;
        try
        {
            Fields = Read(source.Body);
        }
        catch (Exception ex) when (ex is XmlException or IppFormatException)
        {
            Problem = source.IsIpp ? "Body not kept: damaged IPP" : "Body not kept: not XML, or damaged";
            return;
        }
        if (FieldClassifier.Unknown(Fields) is { Count: > 0 } unknown)
            Problem = $"Body not kept: nothing is known about {string.Join(", ", unknown)}";
    }

    public Answer Source { get; }

    /// <summary>Even those of a body that is not kept: their private values may be in the other answers.</summary>
    public IReadOnlyList<Field> Fields { get; } = [];

    /// <summary>Why there is no content. It may name fields, never their values.</summary>
    public string? Problem { get; private set; }

    /// <summary>Private values that could be anywhere in what is not a field.</summary>
    public IEnumerable<string> Texts =>
        [.. Source.Headers.Select(h => $"{h.Key}: {h.Value}"), .. Source.Body is null || Source.IsIpp ? Array.Empty<string>() : [ByteText.FromBytes(Source.Body)]];

    /// <returns>Null if nothing may be written.</returns>
    public byte[]? Clean(Anonymizer anonymizer, IReadOnlyCollection<string> models)
    {
        if (Source.Body is null || Problem is not null) return null;
        try
        {
            var content = Source.IsIpp
                ? IppUsage.Neutralize(IppFields.Rewrite(Source.Body, field => anonymizer.Clean(field.Value)))
                : ByteText.ToBytes(XmlUsage.Neutralize(anonymizer.Clean(ByteText.FromBytes(Source.Body))));
            // The bytes that will be written are checked, not those they come from.
            var fields = Read(content);
            if (PrivacyCheck.FieldsLeft(anonymizer, fields, models) is { Count: > 0 } left)
            {
                Problem = $"Body not kept: a private value is left in {string.Join(", ", left)}";
                return null;
            }
            PrivacyCheck.Require(anonymizer, Source.IsIpp ? [] : [ByteText.FromBytes(content)], fields, models);
            return content;
        }
        catch (Exception ex) when (ex is XmlException or IppFormatException or PrivateDataException)
        {
            Problem = ex is PrivateDataException ? "Body not kept: a private value is left outside of the fields" : "Body not kept: it cannot be anonymised";
            return null;
        }
    }

    private IReadOnlyList<Field> Read(byte[] content) => Source.IsIpp ? IppFields.Read(content) : XmlFields.Read(content);
}
