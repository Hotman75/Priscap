namespace PrinterApp.App.Troubleshooting;

/// <summary>The browser that the user chose.</summary>
public interface ISystemBrowser
{
    /// <summary>Opens a page there. Any failure of the system is thrown as it comes.</summary>
    void Open(Uri page);
}
