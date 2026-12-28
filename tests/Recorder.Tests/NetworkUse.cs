using System.Buffers.Binary;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

namespace PrinterApp.Recorder.Tests;

/// <summary>Reads in a compiled program which of its classes can open a connection or start a program.</summary>
internal static class NetworkUse
{
    private static readonly HashSet<string> Namespaces = ["System.Net.Sockets", "System.Net.WebSockets", "System.Net.Quic", "System.Net.Mail", "System.Net.NetworkInformation"];

    private static readonly HashSet<string> Types =
        ["HttpClient", "HttpMessageInvoker", "SocketsHttpHandler", "HttpClientHandler", "WinHttpHandler", "WebClient", "WebRequest", "HttpWebRequest", "Dns", "Process", "XmlUrlResolver"];

    /// <returns>The outermost classes that create one of these objects, or call one of their static methods.</returns>
    public static IReadOnlyList<string> Users(string assembly)
    {
        using var file = new PEReader(File.OpenRead(assembly));
        var metadata = file.GetMetadataReader();
        var ways = metadata.MemberReferences.Where(m => IsWay(metadata, metadata.GetMemberReference(m))).Select(m => MetadataTokens.GetToken(m)).ToHashSet();
        return [.. metadata.MethodDefinitions.Where(m => Uses(file, metadata.GetMethodDefinition(m), ways)).Select(m => Owner(metadata, m)).Distinct().Order(StringComparer.Ordinal)];
    }

    private static bool IsWay(MetadataReader metadata, MemberReference member)
    {
        if (member.Parent.Kind != HandleKind.TypeReference) return false;
        var type = metadata.GetTypeReference((TypeReferenceHandle)member.Parent);
        if (Namespaces.Contains(metadata.GetString(type.Namespace))) return true;
        if (!Types.Contains(metadata.GetString(type.Name))) return false;
        // Using a client that somebody else made is not a way around the guard.
        return metadata.GetString(member.Name) == ".ctor" || !IsInstance(metadata, member);
    }

    private static bool IsInstance(MetadataReader metadata, MemberReference member) => metadata.GetBlobReader(member.Signature).ReadSignatureHeader().IsInstance;

    /// <summary>A token is written in the code as four bytes. Any place will do: it could only accuse too much.</summary>
    private static bool Uses(PEReader file, MethodDefinition method, HashSet<int> ways)
    {
        if (method.RelativeVirtualAddress == 0) return false;
        var code = file.GetMethodBody(method.RelativeVirtualAddress).GetILBytes() ?? [];
        return Enumerable.Range(0, Math.Max(code.Length - 3, 0)).Any(i => ways.Contains(BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(i))));
    }

    private static string Owner(MetadataReader metadata, MethodDefinitionHandle method)
    {
        var type = metadata.GetTypeDefinition(metadata.GetMethodDefinition(method).GetDeclaringType());
        while (!type.GetDeclaringType().IsNil) type = metadata.GetTypeDefinition(type.GetDeclaringType());
        return metadata.GetString(type.Name);
    }
}
