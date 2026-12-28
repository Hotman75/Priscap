using System.Text;
using PrinterApp.Cli;
using PrinterApp.Discovery.Probing;

// Tries the core from a terminal. What it shows may be private: it writes to the screen only.
Console.OutputEncoding = Encoding.UTF8;
using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    stop.Cancel();
};
try
{
    return args switch
    {
        ["discover", .. var options] when DiscoverOptions.TryParse(options) is { } parsed => await DiscoverCommand.RunAsync(parsed, stop.Token),
        ["attributes", var uri] when Uri.TryCreate(uri, UriKind.Absolute, out var printer) => await AttributesCommand.RunAsync(printer, stop.Token),
        ["caps", var text, .. var json] when json is [] or ["--json"] && DeviceAddress.TryParse(text) is { } address =>
            await CapabilitiesCommand.RunAsync(address, json.Length > 0, stop.Token),
        ["status", var text] when DeviceAddress.TryParse(text) is { } address => await StatusCommand.RunAsync(address, stop.Token),
        ["printers", var folder, "list"] => PrintersCommand.In(folder, isLoopback: false).List(),
        ["printers", var folder, "add", var text] when DeviceAddress.TryParse(text) is { } address =>
            await PrintersCommand.In(folder, isLoopback: false).AddAsync(address, stop.Token),
        ["printers", var folder, "check", .. var loopback] when loopback is [] or ["--loopback"] =>
            await PrintersCommand.In(folder, isLoopback: loopback.Length > 0).CheckAsync(stop.Token),
        _ => Usage(),
    };
}
catch (OperationCanceledException)
{
    return 130;
}

static int Usage()
{
    Console.Error.WriteLine("""
        Usage:
          discover [--loopback] [--seconds n] [--json] [--address <address>] [--scan <range>]
              Lists the devices that announce themselves, the one at this address, and those found by
              trying the printing ports of this range, for example 192.168.1.0/24.
          attributes <ipp or ipps address>
              Shows what a printer says about itself.
          caps <address> [--json]
              Shows what a printer or a scanner can do, who says it and how sure it is.
          status <address>
              Shows the state of a printer, its paper trays and its ink or toner.
          printers <folder> list | add <address> | check [--loopback]
              Keeps printers in this folder, and finds them again even at another address.
        """);
    return 2;
}
