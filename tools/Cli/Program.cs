using System.Text;
using PrinterApp.Cli;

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
        """);
    return 2;
}
