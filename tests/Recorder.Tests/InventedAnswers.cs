using System.Text;
using PrinterApp.Ipp.Wire;
using PrinterApp.Recorder.Reading;

namespace PrinterApp.Recorder.Tests;

/// <summary>Answers that no server had to give.</summary>
internal static class InventedAnswers
{
    public static Answer Page(string content, string path = "/DevMgmt/Page.xml") =>
        new("GET", 80, path, 200, new Dictionary<string, string>(), Encoding.UTF8.GetBytes(content), null);

    public static Answer Attributes(params (string Name, IppValue Value)[] values)
    {
        var attributes = new IppAttributes();
        foreach (var (name, value) in values) attributes.Add(name, value);
        var message = new IppMessage(new(2, 0), 0, 1,
        [
            new(IppTag.OperationAttributes, new IppAttributes().Add("attributes-charset", IppValue.Text(IppTag.Charset, "utf-8"))),
            new(IppTag.PrinterAttributes, attributes),
        ]);
        return new("POST", 631, "/ipp/print", 200, new Dictionary<string, string>(), IppWriter.Write(message), null);
    }

    /// <summary>The page as it would be written.</summary>
    public static string Recorded(string content)
    {
        var recording = Recording.Create([Page(content)]);
        Assert.Null(recording.Summary[0].Problem);
        return Encoding.UTF8.GetString(recording.Files["DevMgmt-Page.xml"]);
    }

    public static IppAttributes Recorded(params (string Name, IppValue Value)[] values)
    {
        var recording = Recording.Create([Attributes(values)]);
        Assert.Null(recording.Summary[0].Problem);
        return IppReader.Read(recording.Files["printer-attributes.ipp"]).Group(IppTag.PrinterAttributes)!;
    }
}
