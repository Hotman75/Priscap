using PrinterApp.Ipp.Client;

namespace PrinterApp.Cli;

internal static class AttributesCommand
{
    public static async Task<int> RunAsync(Uri printer, CancellationToken cancellationToken)
    {
        if (!IppUri.IsValid(printer))
        {
            Console.Error.WriteLine("The address must start with ipp:// or ipps://.");
            return 2;
        }
        using var client = new IppClient(printer);
        try
        {
            var response = await client.GetPrinterAttributesAsync(cancellationToken: cancellationToken);
            foreach (var attribute in response.Printer) Console.WriteLine(Printable.Line($"{attribute.Name} = {string.Join(", ", attribute.Values)}"));
            foreach (var attribute in response.Unsupported) Console.Error.WriteLine(Printable.Line($"not supported: {attribute}"));
            Console.Error.WriteLine(Printable.Line($"IPP {response.Message.Version}, status 0x{response.Message.Code:x4} {response.StatusMessage}"));
            return response.IsSuccess ? 0 : 1;
        }
        catch (IppTransportException ex)
        {
            Console.Error.WriteLine(ex.Message);
            if (ex.HttpStatus is { } status) Console.Error.WriteLine($"HTTP status {(int)status}");
            if (ex.Certificate is { } certificate) Console.Error.WriteLine($"Certificate SHA-256: {certificate.Fingerprint}");
            return 1;
        }
    }
}
