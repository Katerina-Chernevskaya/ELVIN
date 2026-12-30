using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Elvin.Core;
using Native = Elvin.Windows.Desktop;

namespace Elvin.App;

internal sealed class Runner : App
{
    [STAThread]
    public static int Main() => new Runner { ShutdownMode = ShutdownMode.OnExplicitShutdown }.Run();

    protected override async void OnStartup(StartupEventArgs args)
    {
        await Measure(args.Args.Length == 0 ? 6 : int.Parse(args.Args[0]), args.Args.Length > 1);
        Shutdown();
    }
}

internal static class Desktop
{
    internal static string Scenario = "";
    internal static int Reads, Covers, Tracks, Places, Cycle;
    internal static MonitorArea Area = new(new(0, 0, 1280, 800), new(0, 0, 1280, 760), 96, "Probe");
    internal static void Configure(nint handle) => Native.Configure(handle);
    internal static bool HasOverlayStyles(nint handle) => Native.HasOverlayStyles(handle);
    internal static void DestroyIcon(nint handle) => Native.DestroyIcon(handle);
    internal static void Place(nint handle, int left, int top, int size)
    {
        Places++;
        Native.Place(handle, left, top, size);
    }
    internal static bool TrySample(out Position cursor, out Display display)
    {
        cursor = new(220 + (Scenario == "Active" ? 110 * Math.Sin(Stopwatch.GetElapsedTime(0).TotalSeconds * 3) : 0), 200);
        display = new(0, 0, 1280, 800, 1);
        return Cycle % 17 != 16;
    }

    internal sealed class ForegroundProvider : IForegroundProvider, IPlacementProvider
    {
        private bool attached;
        public Action<string>? Failure { get; set; }
        public void BeginTick() { }
        private static WindowSample Sample() => WindowSample.From(new(1, Scenario == "Full" ? Area.Bounds : new(50, 300, 650, 690), false, [Area]));
        public WindowSample Read() { Reads++; return Sample(); }
        public long? Acquire(long candidate) { attached = true; return 1; }
        public WindowSample Track(long token) { Tracks++; return attached && Cycle % 7 != 6 ? Sample() : default; }
        public void Release() => attached = false;
        public IReadOnlyList<MonitorArea> Displays() => Cycle % 11 == 10 ? [] : [Area];
        public bool IsCovered(Placement location) { Covers++; return Cycle % 9 == 8; }
    }
}

public partial class App
{
    private int ticks, updates;
    private object? source;
    private double direction;
    private int placed;

    private void Count(object? sender, EventArgs args)
    {
        ticks++;
        var image = (Image)overlay.Content;
        var scale = ((ScaleTransform)image.RenderTransform).ScaleX;
        if (overlay.IsVisible && (placed != Desktop.Places || source != image.Source || scale != direction)) updates++;
        (placed, source, direction) = (Desktop.Places, image.Source, scale);
    }

    internal async Task Measure(int seconds, bool stress)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        startup = new(new Elvin.Windows.StartupEntry(), null, true);
        overlay = new(128, message => throw new InvalidOperationException(message));
        menu.Items.Add("Pause");
        menu.Items.Add("Resume");
        timer.Tick += Tick;
        timer.Tick += Count;
        using var process = Process.GetCurrentProcess();
        Console.WriteLine("Scenario,Seconds,CPU,WorkingMiB,PrivateMiB,ManagedMiB,Handles,Threads,Ticks,Updates,Reads,Tracks,Covers,Gen0,Gen1,Gen2,Uptime");
        foreach (string scenario in stress ? new[] { "Stress" } : new[] { "Active", "Still", "Rest", "Sleep", "Edge", "Nap", "Full", "Hide", "Pause" })
        {
            Desktop.Scenario = scenario;
            var mode = scenario switch
            {
                "Active" or "Still" => PlacementMode.FollowCursor,
                "Edge" or "Nap" => PlacementMode.DesktopCompanion,
                _ => PlacementMode.StayHere
            };
            settings = new(Placement: mode);
            behavior = new(new());
            placement = new(provider, new(false, true));
            placement.Select(mode);
            animations = new VisualCoordinator(overlay.Character!.Clips, new Random(42));
            visibility.Manual = scenario == "Hide";
            Resume();
            if (scenario is "Sleep" or "Nap") behavior.Advance(TimeSpan.FromSeconds(125), false);
            if (scenario is "Rest" or "Edge") behavior.Advance(TimeSpan.FromSeconds(16), false);
            if (scenario == "Pause") Pause();
            await Task.Delay(2200);
            for (int index = 0; index < seconds; index++)
            {
                ticks = updates = Desktop.Reads = Desktop.Tracks = Desktop.Covers = 0;
                var start = Stopwatch.GetTimestamp();
                var cpu = process.TotalProcessorTime;
                int young = GC.CollectionCount(0), middle = GC.CollectionCount(1), old = GC.CollectionCount(2);
                if (stress) Exercise(index);
                await Task.Delay(1000);
                process.Refresh();
                double duration = Stopwatch.GetElapsedTime(start).TotalSeconds;
                double usage = (process.TotalProcessorTime - cpu).TotalSeconds * 100 / duration / Environment.ProcessorCount;
                Console.WriteLine($"{scenario},{duration:F3},{usage:F4},{process.WorkingSet64/1048576d:F2},{process.PrivateMemorySize64/1048576d:F2},{GC.GetTotalMemory(false)/1048576d:F2},{process.HandleCount},{process.Threads.Count},{ticks},{updates},{Desktop.Reads},{Desktop.Tracks},{Desktop.Covers},{GC.CollectionCount(0)-young},{GC.CollectionCount(1)-middle},{GC.CollectionCount(2)-old},{(DateTime.Now-process.StartTime).TotalSeconds:F1}");
            }
            Pause();
        }
        timer.Tick -= Count;
#if PHASE6B
        if (stress)
        {
            Listen(false);
            Listen(false);
            if (listening || timer.IsEnabled || overlay.BitmapCount != 58) throw new InvalidOperationException("Shutdown invariant");
        }
#endif
    }

    private void Exercise(int index)
    {
        Desktop.Cycle = index;
        Pause();
        settings = settings with { Placement = (PlacementMode)(index % 3), SizeDip = 96 + 32 * (index % 4), Appearance = (Appearance)(index % 2) };
        placement.Select(settings.Placement);
        visibility.Manual = index % 5 == 1;
        Desktop.Area = Desktop.Area with { Dpi = index % 2 == 0 ? 96u : 144u };
#if PHASE6B
        Listen(true);
        Listen(true);
        SystemChange(Suppression.Locked, true);
        SystemChange(Suppression.Locked, false);
        if (timer.IsEnabled || behavior.State != BehaviorState.Paused) throw new InvalidOperationException("Manual pause lost");
#endif
        Resume();
        behavior.Advance(TimeSpan.FromSeconds(125), false);
#if PHASE6B
        bool manual = visibility.Manual;
        SystemChange(Suppression.Locked, true);
        SystemChange(Suppression.Suspended, true);
        SystemChange(Suppression.Locked, false);
        if (timer.IsEnabled || overlay.IsVisible) throw new InvalidOperationException("System suppression lost");
        SystemChange(Suppression.Suspended, false);
        SystemChange(Suppression.Suspended, false);
        if (!timer.IsEnabled || behavior.State != BehaviorState.Sleeping || visibility.Manual != manual)
            throw new InvalidOperationException("Restore invariant");
        displayDirty = true;
#endif
        wakeRequested = true;
        var draft = new SettingsWindow(settings, overlay.Character, _ => "Isolated", startup);
        var view = new DiagnosticsWindow(overlay.Character!.Versions);
#if PHASE6B
        view.StartPerformance(() => new(tickCount, overlay.Presentations, observations, covers, timer.Interval.TotalMilliseconds,
            visibility.SystemState, errors.Latest, overlay.BitmapCount));
#endif
        view.Refresh(settings, behavior.State, animations as VisualCoordinator, currentClip, awareness.Current, placement, visibility, startup.Status());
        foreach (Window window in new Window[] { draft, view })
        {
            window.ShowActivated = window.ShowInTaskbar = false;
            window.Left = -30000;
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Show();
            window.Close();
        }
    }
}
