using PrinterApp.BridgeGen;

// Writes the TypeScript side of the bridge from the C# contract.
// Usage: dotnet run --project tools/BridgeGen -- <file> [--check]
if (args.Length == 0)
{
    Console.Error.WriteLine("Usage: BridgeGen <file> [--check]");
    return 2;
}
var expected = ContractWriter.Write();
if (!args.Contains("--check"))
{
    File.WriteAllText(args[0], expected);
    return 0;
}
if (File.Exists(args[0]) && File.ReadAllText(args[0]).ReplaceLineEndings("\n") == expected) return 0;
Console.Error.WriteLine($"{args[0]} is out of date. Run BridgeGen without --check.");
return 1;
