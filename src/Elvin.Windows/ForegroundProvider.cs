using System.Runtime.InteropServices;
using System.Text;
using Elvin.Core;

namespace Elvin.Windows;

public static partial class Desktop
{
    public sealed class ForegroundProvider : IForegroundProvider, IPlacementProvider
    {
        private const int ExtendedFrameBounds = 9, Cloaked = 14;
        private readonly StringBuilder className = new(256);
        private readonly record struct Identity(nint Handle, uint Process, uint Thread, string Class);
        private Identity? previous, attached;
        private long identifier, sequence;
        public Action<string>? Failure { get; set; }
        private WindowSnapshot? sameTick;

        public void BeginTick() => sameTick = null;

        private Identity? Identify(nint handle)
        {
            uint thread = GetWindowThreadProcessId(handle, out uint process);
            return thread == 0 || GetClassNameW(handle, className, className.Capacity) == 0
                ? null : new(handle, process, thread, className.ToString());
        }

        public WindowSample Read()
        {
            nint handle = GetForegroundWindow();
            var identity = Identify(handle);
            if (identity != previous)
                identifier++;
            previous = identity;
            var sample = identity is { } target ? Inspect(target, identifier) : WindowSample.Unavailable();
            if (GetForegroundWindow() != handle)
                sample = WindowSample.Unavailable();
            if (sample.Window == null)
                previous = null;
            sameTick = sample.Window;
            return sample;
        }

        public long? Acquire(long candidate)
        {
            if (candidate != identifier || previous is not { } target || GetForegroundWindow() != target.Handle ||
                Identify(target.Handle) != target)
                return null;
            attached = target;
            return ++sequence;
        }

        public WindowSample Track(long token)
        {
            if (token == sequence && attached is { } target && Identify(target.Handle) == target)
            {
                var sample = previous == target && sameTick != null ? WindowSample.From(sameTick with { Id = token }) : Inspect(target, token);
                if (sample.Window == null)
                    Release();
                return sample;
            }
            if (token == sequence)
            {
                if (attached != null) Failure?.Invoke("Window attachment no longer valid; checking fallback");
                Release();
            }
            return WindowSample.Unavailable();
        }

        public void Release() => attached = null;

        private delegate bool WindowCallback(nint handle, nint context);
        [DllImport("user32.dll")] private static extern bool EnumWindows(WindowCallback callback, nint context);

        public bool IsCovered(Placement location)
        {
            if (attached is not { } support)
                return false;
            var layers = new List<Layer>();
            var footprint = Occlusion.Footprint(location);
            int remaining = 512;
            bool Visit(nint handle, nint context)
            {
                if (handle == support.Handle)
                {
                    if (Identify(handle) == support)
                        layers.Add(new(true, WindowStatus.Eligible, default));
                    return false;
                }
                if (--remaining == 0)
                    return false;
                if (IsWindowVisible(handle) && !IsIconic(handle) && GetWindowRect(handle, out var rect) &&
                    Pixels(rect).Intersect(footprint) != null && Identify(handle) is { } candidate &&
                    candidate.Class is not ("tooltips_class32" or "SysShadow") &&
                    (GetWindowLongW(handle, ExtendedStyle) & 0x20) == 0 &&
                    Frame(candidate, out var frame) == WindowStatus.Eligible)
                    layers.Add(new(false, WindowStatus.Eligible, Pixels(frame)));
                return true;
            }
            if (!EnumWindows(Visit, 0) && (layers.Count == 0 || !layers[^1].Support))
                Failure?.Invoke("Occlusion scan incomplete; retrying");
            return Occlusion.Covered(location, layers);
        }

        private static WindowStatus Frame(Identity target, out Rect frame)
        {
            frame = default;
            nint handle = target.Handle;
            bool shell = handle == GetDesktopWindow() || handle == GetShellWindow() ||
                target.Class is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "#32768";
            bool cloakQueryFailed = DwmGetWindowAttribute(handle, Cloaked, out int cloak, sizeof(int)) != 0;
            var status = WindowSample.Classify(target.Process == Environment.ProcessId, shell,
                IsWindowVisible(handle), IsIconic(handle), cloak != 0);
            if (status != WindowStatus.Eligible)
                return status;
            if (cloakQueryFailed)
                return WindowStatus.Unavailable;

            if ((DwmGetWindowAttribute(handle, ExtendedFrameBounds, out frame, Marshal.SizeOf<Rect>()) != 0 ||
                !Pixels(frame).IsValid) && !GetWindowRect(handle, out frame))
                return WindowStatus.Unavailable;
            return Pixels(frame).IsValid ? WindowStatus.Eligible : WindowStatus.InvalidBounds;
        }

        private WindowSample Inspect(Identity target, long id)
        {
            var status = Frame(target, out var frame);
            if (status is WindowStatus.Unavailable or WindowStatus.InvalidBounds)
                Failure?.Invoke("Window geometry unavailable; retrying");
            if (status != WindowStatus.Eligible)
                return WindowSample.Unavailable(status);
            nint handle = target.Handle;
            var bounds = Pixels(frame);

            var monitors = Monitors(frame);
            bool maximized = IsZoomed(handle);
            if (Identify(handle) != target || !IsWindowVisible(handle) || IsIconic(handle))
                return WindowSample.Unavailable();
            return WindowSample.From(new(id, bounds, maximized, monitors));
        }

        public IReadOnlyList<MonitorArea> Displays() => Monitors(default, true);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DisplayInfo
        {
            public MonitorInfo Info;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
        }

        [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
        private static extern bool ReadDisplay(nint monitor, ref DisplayInfo info);

        private IReadOnlyList<MonitorArea> Monitors(Rect frame, bool all = false)
        {
            var bounds = Pixels(frame);
            var monitors = new List<MonitorArea>();
            long largest = 0;
            bool AddMonitor(nint monitor, nint context, nint rectangle, nint data)
            {
                var display = new DisplayInfo { Info = new() { Size = Marshal.SizeOf<DisplayInfo>() } };
                if (!ReadDisplay(monitor, ref display) || GetDpiForMonitor(monitor, 0, out uint dpi, out _) != 0 || dpi == 0)
                    return false;
                var info = display.Info;
                var area = new MonitorArea(Pixels(info.Bounds), Pixels(info.WorkArea), dpi, display.Device);
                if (all)
                    monitors.Add(area);
                else if (bounds.Intersect(area.Bounds) is { } overlap)
                {
                    long pixels = overlap.Width * overlap.Height;
                    monitors.Insert(pixels > largest ? 0 : monitors.Count, area);
                    largest = Math.Max(largest, pixels);
                }
                return true;
            }

            bool success = all ? EnumDisplayMonitors(0, 0, AddMonitor, 0) : EnumDisplayMonitors(0, ref frame, AddMonitor, 0);
            if (!success) Failure?.Invoke("Monitor geometry or DPI unavailable; retrying");
            return success ? monitors : [];
        }

        private static PixelBounds Pixels(Rect value) => new(value.Left, value.Top, value.Right, value.Bottom);
        private delegate bool MonitorCallback(nint monitor, nint context, nint bounds, nint data);

        [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
        [DllImport("user32.dll")] private static extern nint GetDesktopWindow();
        [DllImport("user32.dll")] private static extern nint GetShellWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint handle, out uint process);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int GetClassNameW(nint handle, StringBuilder name, int length);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint handle);
        [DllImport("user32.dll")] private static extern bool IsIconic(nint handle);
        [DllImport("user32.dll")] private static extern bool IsZoomed(nint handle);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(nint handle, out Rect bounds);
        [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(nint context, ref Rect clip, MonitorCallback callback, nint data);
        [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(nint context, nint clip, MonitorCallback callback, nint data);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(nint handle, int attribute, out Rect value, int size);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(nint handle, int attribute, out int value, int size);
    }
}
