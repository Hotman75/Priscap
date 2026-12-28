using System.Reflection;
using System.Text;
using System.Text.Json;
using PrinterApp.Bridge.Contract;

namespace PrinterApp.BridgeGen;

/// <summary>Gives the TypeScript name of a C# type and declares the types met on the way.</summary>
internal sealed class TypeWriter
{
    private readonly SortedDictionary<string, string> _declarations = new(StringComparer.Ordinal);
    private readonly NullabilityInfoContext _nullability = new();

    public string Declarations() => string.Concat(_declarations.Values.Select(d => d + "\n\n"));

    public string Name(Type type)
    {
        if (Nullable.GetUnderlyingType(type) is { } inner) return $"{Name(inner)} | null";
        if (type == typeof(Nothing)) return "Record<string, never>";
        if (type == typeof(string)) return "string";
        if (type == typeof(bool)) return "boolean";
        if (type == typeof(int) || type == typeof(long) || type == typeof(double)) return "number";
        if (ListItem(type) is { } item) return $"readonly ({Name(item)})[]";
        if (type.Namespace != typeof(BridgeContract).Namespace)
            throw new NotSupportedException($"{type} cannot cross the bridge.");
        if (!_declarations.ContainsKey(type.Name))
        {
            _declarations[type.Name] = "";
            _declarations[type.Name] = type.IsEnum ? DeclareEnum(type) : DeclareObject(type);
        }
        return type.Name;
    }

    private static Type? ListItem(Type type) =>
        type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IReadOnlyList<>)
            ? type.GetGenericArguments()[0]
            : null;

    private static string DeclareEnum(Type type) =>
        $"export type {type.Name} = {string.Join(" | ", Enum.GetNames(type).Select(n => $"'{Camel(n)}'"))};";

    private string DeclareObject(Type type)
    {
        var text = new StringBuilder($"export interface {type.Name} {{\n");
        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            var name = Name(property.PropertyType);
            var nullable = !property.PropertyType.IsValueType
                && _nullability.Create(property).ReadState == NullabilityState.Nullable;
            text.Append($"  readonly {Camel(property.Name)}: {name}{(nullable ? " | null" : "")};\n");
        }
        return text.Append('}').ToString();
    }

    private static string Camel(string name) => JsonNamingPolicy.CamelCase.ConvertName(name);
}
