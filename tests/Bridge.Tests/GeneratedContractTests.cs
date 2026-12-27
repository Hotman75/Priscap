using PrinterApp.BridgeGen;
using PrinterApp.Tests;

namespace PrinterApp.Bridge.Tests;

public class GeneratedContractTests
{
    [Fact]
    public void The_typescript_contract_is_up_to_date()
    {
        var file = Path.Combine(SourceTree.Root, "ui", "bridge", "contract.generated.ts");
        // To update it: dotnet run --project tools/BridgeGen -- ui/bridge/contract.generated.ts
        Assert.Equal(ContractWriter.Write(), File.ReadAllText(file).ReplaceLineEndings("\n"));
    }
}
