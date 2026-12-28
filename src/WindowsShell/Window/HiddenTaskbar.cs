using System.Runtime.InteropServices;

namespace PrinterApp.WindowsShell.Window;

/// <summary>
/// A taskbar that hides itself comes back when the pointer touches its edge of the screen. A maximized window without a
/// title would cover that edge entirely, and the taskbar would stay hidden.
/// </summary>
internal static partial class HiddenTaskbar
{
    private const int Room = 2;

    private const uint GetState = 4, GetHiddenBarOf = 11;
    private const int HidesItself = 1;
    private const int Left = 0, Top = 1, Right = 2, Bottom = 3;

    /// <param name="window">Where the window is about to be.</param>
    /// <param name="content">The four sides of the content of the window, on the screen, as Windows is about to use them.</param>
    public static void LeaveRoom(Rectangle window, nint content)
    {
        var request = new Request { Size = Marshal.SizeOf<Request>() };
        if (((int)SHAppBarMessage(GetState, ref request) & HidesItself) == 0) return;
        var screen = Screen.FromRectangle(window).Bounds;
        for (var edge = Left; edge <= Bottom; edge++)
        {
            request = new() { Size = Marshal.SizeOf<Request>(), Edge = edge, X1 = screen.Left, Y1 = screen.Top, X2 = screen.Right, Y2 = screen.Bottom };
            if (SHAppBarMessage(GetHiddenBarOf, ref request) == 0) continue;
            // The sides are in the order of the edges.
            Marshal.WriteInt32(content, edge * 4, Marshal.ReadInt32(content, edge * 4) + (edge is Left or Top ? Room : -Room));
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Request
    {
        public int Size;
        public nint Window;
        public uint Callback;
        public int Edge;
        public int X1, Y1, X2, Y2;
        public nint Parameter;
    }

    [LibraryImport("shell32.dll")]
    private static partial nint SHAppBarMessage(uint message, ref Request request);
}
