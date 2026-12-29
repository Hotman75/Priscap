using System.Reflection;

namespace PrinterApp.App;

/// <summary>The product identity, written once in the build settings and read from the assembly.</summary>
/// <param name="UpdateUrl">Where the latest release is described.</param>
/// <param name="UpdateKey">What proves that a package comes from the publisher. Empty when this build cannot be updated.</param>
public sealed record ProductInfo(string Name, string FileName, string Version, string RepositoryUrl, string UpdateUrl, string UpdateKey)
{
    public static ProductInfo Current { get; } = Read(typeof(ProductInfo).Assembly);

    private static ProductInfo Read(Assembly assembly)
    {
        var metadata = assembly.GetCustomAttributes<AssemblyMetadataAttribute>().ToLookup(a => a.Key, a => a.Value);
        string Value(string key) => metadata[key].FirstOrDefault()
            ?? throw new InvalidOperationException($"Missing build information: {key}");
        return new ProductInfo(
            assembly.GetCustomAttribute<AssemblyProductAttribute>()!.Product,
            Value("ProductFileName"),
            assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion,
            Value("ProductRepository"),
            Value("ProductUpdates"),
            Value("ProductUpdateKey"));
    }
}
