using System.ComponentModel;
using System.Runtime.InteropServices;
using Elvin.Core;

namespace Elvin.Windows;

public static partial class Desktop
{
    private const int ExtendedStyle = -20;
    private const int OverlayStyles = 0x80000 | 0x20 | 0x80 | 0x08000000;
    private const uint NoActivate = 0x0010;
    private const uint NearestMonitor = 2;

    public static bool TrySample(out Position cursor, out Display display)
    {
        cursor = default;
        display = default;
        if (!GetCursorPos(out var point))
            return false;

        nint monitor = MonitorFromPoint(point, NearestMonitor);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfoW(monitor, ref info) || GetDpiForMonitor(monitor, 0, out uint dpi, out _) != 0 || dpi == 0)
            return false;

        cursor = new(point.X, point.Y);
        var bounds = info.Bounds;
        display = new(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom, dpi / 96d);
        return true;
    }

    public static void Configure(nint handle)
    {
        int style = GetWindowLongW(handle, ExtendedStyle);
        SetWindowLongW(handle, ExtendedStyle, style | OverlayStyles);
        if (!HasOverlayStyles(handle))
            throw new Win32Exception(Marshal.GetLastPInvokeError());
    }

    public static bool HasOverlayStyles(nint handle) =>
        (GetWindowLongW(handle, ExtendedStyle) & OverlayStyles) == OverlayStyles;

    public static void Place(nint handle, int left, int top, int size)
    {
        if (!SetWindowPos(handle, -1, left, top, size, size, NoActivate))
            throw new Win32Exception(Marshal.GetLastPInvokeError());
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public Rect Bounds, WorkArea;
        public uint Flags;
    }

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out Point point);

    [DllImport("user32.dll")]
    private static extern nint MonitorFromPoint(Point point, uint flags);

    [DllImport("user32.dll")]
    private static extern bool GetMonitorInfoW(nint monitor, ref MonitorInfo info);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(nint monitor, int type, out uint horizontal, out uint vertical);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int GetWindowLongW(nint handle, int index);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int SetWindowLongW(nint handle, int index, int value);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(nint handle, nint after, int left, int top, int width, int height, uint flags);

    [DllImport("user32.dll")]
    public static extern bool DestroyIcon(nint icon);
}
