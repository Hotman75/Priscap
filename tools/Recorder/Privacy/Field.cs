namespace PrinterApp.Recorder.Privacy;

internal enum FieldOrigin
{
    XmlElement,
    XmlAttribute,
    XmlComment,
    Ipp,

    /// <summary>An IPP value from a list of the standard: keyword, charset, language, scheme, format.</summary>
    IppKeyword,
}

/// <summary>A value of an answer, with the name of its place.</summary>
/// <param name="Name">Without its prefix.</param>
/// <param name="Value">One character per byte, as in <see cref="ByteText"/>.</param>
internal readonly record struct Field(string Name, string Value, FieldOrigin Origin);
