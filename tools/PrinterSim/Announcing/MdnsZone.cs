using System.Net;

namespace PrinterApp.PrinterSim.Announcing;

/// <summary>What there is to say about the simulated services, all of them on this machine.</summary>
/// <param name="isTerse">Answers strictly what is asked, as some printers do, instead of adding what comes next.</param>
internal sealed class MdnsZone(IReadOnlyList<AnnouncedService> services, bool isTerse)
{
    public const ushort Address = 1, Pointer = 12, Text = 16, Service = 33, Any = 255;

    private static readonly string[] TypeList = ["_services", "_dns-sd", "_udp", "local"], Host = ["simulated-printer", "local"];

    /// <summary>One packet per service, to stay far below the size limit.</summary>
    public IEnumerable<byte[]> Answer(MdnsQuestion question)
    {
        if (services.Count > 0 && IsNamed(question, TypeList) && question.Type is Pointer or Any)
        {
            var types = new MdnsAnswerWriter(question);
            foreach (var type in services.Select(s => s.Type).Distinct()) types.Pointer(TypeList, TypeName(type));
            yield return types.Finish();
        }
        if (IsNamed(question, Host) && question.Type is Address or Any)
        {
            var address = new MdnsAnswerWriter(question);
            WriteHost(address);
            yield return address.Finish();
        }
        foreach (var service in services)
        {
            if (Browsed(question, service) is { } browsed)
            {
                var answer = new MdnsAnswerWriter(question);
                answer.Pointer(browsed, InstanceName(service));
                if (!isTerse) Describe(answer, service, Any);
                yield return answer.Finish();
            }
            else if (IsNamed(question, InstanceName(service)) && question.Type is Service or Text or Any)
            {
                var answer = new MdnsAnswerWriter(question);
                Describe(answer, service, question.Type);
                yield return answer.Finish();
            }
        }
    }

    private void Describe(MdnsAnswerWriter answer, AnnouncedService service, ushort type)
    {
        if (type is Service or Any) answer.Service(InstanceName(service), service.Port, Host);
        if (type is Text or Any) answer.Text(InstanceName(service), service.Text);
        if (type is Service or Any && !isTerse) WriteHost(answer);
    }

    private static void WriteHost(MdnsAnswerWriter answer) => answer.Address(Host, IPAddress.Loopback.GetAddressBytes());

    /// <summary>The type or the subtype under which this service is being looked for.</summary>
    private static string[]? Browsed(MdnsQuestion question, AnnouncedService service) =>
        question.Type is not (Pointer or Any) ? null
            : service.Subtypes.Select(s => (string[])[s, "_sub", .. TypeName(service.Type)])
                .Prepend(TypeName(service.Type))
                .FirstOrDefault(name => IsNamed(question, name));

    private static bool IsNamed(MdnsQuestion question, string[] name) =>
        question.Name.Equals(string.Join('.', name), StringComparison.OrdinalIgnoreCase);

    private static string[] TypeName(string type) => [.. type.Split('.'), "local"];

    private static string[] InstanceName(AnnouncedService service) => [service.Instance, .. TypeName(service.Type)];
}
