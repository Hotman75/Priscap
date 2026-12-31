using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace PrinterApp.WindowsPlatform.Network;

/// <summary>How Windows treats a network, as the user chose.</summary>
internal enum NetworkKind { Public, Private, Domain }

/// <param name="Adapter">The network card, as .NET names it too.</param>
internal sealed record JoinedNetwork(Guid Adapter, string Name, NetworkKind Kind);

/// <summary>The networks that this computer has joined, from the Network List Manager of Windows.</summary>
[SupportedOSPlatform("windows")]
internal static class NetworkList
{
    private static readonly Guid Manager = new("DCB00C01-570F-4A9B-8D69-199FDBA5723B");

    public static IReadOnlyList<JoinedNetwork> Read()
    {
        var type = Type.GetTypeFromCLSID(Manager, throwOnError: true)!;
        var manager = (INetworkListManager)Activator.CreateInstance(type)!;
        var joined = new List<JoinedNetwork>();
        var connections = manager.GetNetworkConnections();
        while (connections.Next(1, out var connection, out var count) == 0 && count == 1)
        {
            var network = connection.GetNetwork();
            joined.Add(new(connection.GetAdapterId(), network.GetName(), (NetworkKind)network.GetCategory()));
        }
        return joined;
    }

    // Only what is read, in the order of Windows: the methods before it hold their place.

    [ComImport, Guid("DCB00000-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface INetworkListManager
    {
        void GetNetworks();
        void GetNetwork();
        IEnumNetworkConnections GetNetworkConnections();
    }

    [ComImport, Guid("DCB00006-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface IEnumNetworkConnections
    {
        void NewEnum();

        [PreserveSig]
        int Next(uint wanted, out INetworkConnection connection, out uint count);
    }

    [ComImport, Guid("DCB00005-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface INetworkConnection
    {
        INetwork GetNetwork();
        void IsConnectedToInternet();
        void IsConnected();
        void GetConnectivity();
        void GetConnectionId();
        Guid GetAdapterId();
    }

    [ComImport, Guid("DCB00002-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface INetwork
    {
        [return: MarshalAs(UnmanagedType.BStr)]
        string GetName();
        void SetName();
        void GetDescription();
        void SetDescription();
        void GetNetworkId();
        void GetDomainType();
        void GetNetworkConnections();
        void GetTimeCreatedAndConnected();
        void IsConnectedToInternet();
        void IsConnected();
        void GetConnectivity();
        int GetCategory();
    }
}
