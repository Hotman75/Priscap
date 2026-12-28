using PrinterApp.Ipp;
using PrinterApp.Ipp.Wire;

namespace PrinterApp.PrinterSim.Printing;

/// <summary>Get-Printer-Attributes and Identify-Printer.</summary>
internal sealed class PrinterOperations(PrinterContext printer, Action<IdentifyRequest> identified)
{
    /// <summary>Large: given only when asked by name (PWG 5100.7).</summary>
    private const string OnDemand = "media-col-database";

    private static readonly HashSet<string> GroupNames = ["all", "printer-description", "job-template", "job-description"];

    public IppAnswer GetPrinterAttributes(IppMessage request)
    {
        var operation = request.Operation();
        var all = printer.Attributes();
        if (operation.Text("document-format") is { } format && !all.Lists("document-format-supported", format))
            throw new IppRefusal(IppStatus.DocumentFormatNotSupported, "This document format is not supported.", operation.Only("document-format"));

        var requested = operation["requested-attributes"].Select(v => v.ToString()).ToHashSet();
        if (requested.Count == 0) requested.Add("all");
        var template = all["job-creation-attributes-supported"]
            .SelectMany(n => new[] { $"{n}-default", $"{n}-supported", $"{n}-ready" }).ToHashSet();

        var chosen = new IppAttributes();
        foreach (var (name, values) in all)
        {
            var group = template.Contains(name) ? "job-template" : "printer-description";
            var isInGroup = name != OnDemand && (requested.Contains("all") || requested.Contains(group));
            if (isInGroup || requested.Contains(name)) chosen.Add(name, values);
        }
        var answer = new IppAnswer { Groups = [new(IppTag.PrinterAttributes, chosen)] };
        var unknown = operation["requested-attributes"].Where(v => !all.Contains(v.ToString()) && !GroupNames.Contains(v.ToString())).ToList();
        return unknown.Count == 0 ? answer : answer with
        {
            Status = IppStatus.OkIgnoredOrSubstitutedAttributes,
            Unsupported = new IppAttributes().Add("requested-attributes", unknown),
        };
    }

    /// <summary>PWG 5100.13: an unknown action is ignored, and the others are done.</summary>
    public IppAnswer IdentifyPrinter(IppMessage request)
    {
        var operation = request.Operation();
        var all = printer.Attributes();
        var asked = operation.Contains("identify-actions") ? operation["identify-actions"] : all["identify-actions-default"];
        var refused = asked.Where(v => !all.Lists("identify-actions-supported", v.ToString())).ToList();
        identified(new([.. asked.Except(refused).Select(v => v.ToString())], operation.Text("message")));
        return refused.Count == 0 ? new() : new(IppStatus.OkIgnoredOrSubstitutedAttributes)
        {
            Unsupported = new IppAttributes().Add("identify-actions", refused),
        };
    }
}
