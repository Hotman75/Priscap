using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace PrinterApp.WindowsPlatform.Printing.Spooler;

/// <summary>The functions of Windows that read and change its print queues.</summary>
[SupportedOSPlatform("windows")]
internal static unsafe partial class SpoolerApi
{
    public const int AccessDenied = 5;
    public const int BufferTooSmall = 122;
    public const int ServiceStopped = 1722;
    public const int EndpointGone = 1753;

    /// <summary>Those of this computer, and those that this user takes from another one.</summary>
    public const uint EveryPrinter = 2 | 4;
    public const uint PrinterDetails = 2;
    public const uint JobSummary = 1;

    public const uint Pause = 1;
    public const uint Resume = 2;
    public const uint DeleteJob = 5;

    public const uint Administer = 0x4;
    public const uint Use = 0x8;

    public const uint StatusPaused = 0x1;
    public const uint WorkOffline = 0x400;

    [LibraryImport("winspool.drv", EntryPoint = "EnumPrintersW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool EnumPrinters(uint flags, string? name, uint level, byte* buffer, uint size, out uint needed, out uint count);

    [LibraryImport("winspool.drv", EntryPoint = "OpenPrinterW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool OpenPrinter(string name, out nint printer, in PrinterDefaults defaults);

    [LibraryImport("winspool.drv", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool ClosePrinter(nint printer);

    [LibraryImport("winspool.drv", EntryPoint = "GetPrinterW", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetPrinter(nint printer, uint level, byte* buffer, uint size, out uint needed);

    [LibraryImport("winspool.drv", EntryPoint = "SetPrinterW", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetPrinter(nint printer, uint level, byte* data, uint command);

    [LibraryImport("winspool.drv", EntryPoint = "EnumJobsW", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool EnumJobs(nint printer, uint first, uint most, uint level, byte* buffer, uint size, out uint needed, out uint count);

    [LibraryImport("winspool.drv", EntryPoint = "SetJobW", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetJob(nint printer, uint job, uint level, byte* data, uint command);
}

/// <summary>PRINTER_DEFAULTS.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct PrinterDefaults
{
    public nint DataType;
    public nint DeviceMode;
    public uint Access;
}

/// <summary>PRINTER_INFO_2.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct PrinterInfo
{
    public char* ServerName;
    public char* PrinterName;
    public char* ShareName;
    public char* PortName;
    public char* DriverName;
    public char* Comment;
    public char* Location;
    public nint DeviceMode;
    public char* SeparatorFile;
    public char* PrintProcessor;
    public char* DataType;
    public char* Parameters;
    public nint SecurityDescriptor;
    public uint Attributes;
    public uint Priority;
    public uint DefaultPriority;
    public uint StartTime;
    public uint UntilTime;
    public uint Status;
    public uint Jobs;
    public uint AveragePagesPerMinute;
}

/// <summary>JOB_INFO_1.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct JobInfo
{
    public uint JobId;
    public char* PrinterName;
    public char* MachineName;
    public char* UserName;
    public char* Document;
    public char* DataType;
    public char* StatusText;
    public uint Status;
    public uint Priority;
    public uint Position;
    public uint TotalPages;
    public uint PagesPrinted;
    public fixed ushort Submitted[8];
}
