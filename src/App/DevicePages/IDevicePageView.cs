using PrinterApp.Bridge.Contract;

namespace PrinterApp.App.DevicePages;

/// <summary>Shows the page of a printer over the interface, shut away from it, from the files and from the rest of the network.</summary>
/// <remarks>Called from any thread; each call returns at once, and they are followed in order.</remarks>
public interface IDevicePageView
{
    /// <summary>Takes the place of the page shown before.</summary>
    void Open(DevicePageTarget target);

    void Place(DevicePagePlace place);

    void Close();
}

/// <param name="Hosts">The names and addresses of the printer: nothing else may be reached. IPv6 addresses are in brackets.</param>
public sealed record DevicePageTarget(Uri Address, IReadOnlyList<string> Hosts, IDevicePageWatcher Watcher);

/// <summary>Is told what becomes of a page. Calls for a page that was left are ignored.</summary>
public interface IDevicePageWatcher
{
    /// <param name="fingerprint">SHA-256 of the certificate, in lowercase hexadecimal.</param>
    bool IsTrusted(string fingerprint);

    void Shown(Uri address);

    /// <summary>The page is not shown, because of this certificate.</summary>
    void Unverified(string fingerprint);

    void Failed();

    void Stopped();

    void Refused(DevicePageRefusal refusal);
}
