using PrinterApp.Devices.Status;
using PrinterApp.Discovery.Probing;

namespace PrinterApp.Cli;

/// <summary>Shows how a printer is: its state, what it signals, its trays and its supplies.</summary>
internal static class StatusCommand
{
    public static async Task<int> RunAsync(DeviceAddress address, CancellationToken cancellationToken)
    {
        var devices = await DeviceLookup.AskAsync(address, cancellationToken);
        if (devices.Count == 0) return 1;
        foreach (var device in devices)
        {
            var status = await PrinterStatusReader.For(address.Host, device).ReadAsync(cancellationToken);
            foreach (var line in Lines(status)) Console.WriteLine(Printable.Line(line));
        }
        return 0;
    }

    internal static IEnumerable<string> Lines(PrinterStatus status)
    {
        yield return $"{status.State}{(status.AcceptsJobs == false ? ", refuses new jobs" : "")}";
        foreach (var condition in status.Conditions)
        {
            var isAboutTrays = condition.Kind == ConditionKind.PaperEmpty;
            var subjects = condition.Subjects.Select(i => isAboutTrays ? status.Trays[i].Name : status.Supplies[i].Name);
            yield return $"  {condition} {condition.Reason}: {string.Join(", ", subjects)}".TrimEnd(' ', ':');
        }
        foreach (var tray in status.Trays)
            yield return $"  tray {tray.Name}: {tray.State}, {tray.Width / 1000} x {tray.Length / 1000} mm{(tray.IsForPhotos ? ", photo" : "")}";
        foreach (var supply in status.Supplies)
            yield return $"  {supply.Kind} {supply.Name}: {supply.State}, {(supply.Percent is { } percent ? $"{percent}%" : "level unknown")} {string.Join(" ", supply.Colors)}";
    }
}
