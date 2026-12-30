using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using Elvin.Core;
using Elvin.Rendering;
using Elvin.Windows;
using Forms = System.Windows.Forms;

namespace Elvin.App;

public partial class App : System.Windows.Application
{
    private readonly DispatcherTimer timer = new();
    private readonly Stopwatch interval = new();
    private readonly Forms.ContextMenuStrip menu = new();
    private readonly Forms.NotifyIcon tray = new();
    private readonly Forms.ToolStripMenuItem appearances = new("Appearance");
    private readonly Forms.ToolStripMenuItem sizes = new("Size");
    private SettingsWindow? editor;
    private DiagnosticsWindow? diagnostics;
    private AboutWindow? about;
    private readonly Forms.ToolStripMenuItem modes = new("Placement");
    private readonly Forms.ToolStripMenuItem place = new("Place Here… (3 seconds)");
    private readonly Desktop.ForegroundProvider provider = new();
    private readonly WindowAwareness awareness;
    private PlacementCoordinator placement = null!;
    private AnimationId? currentClip;
    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ELVIN", "settings.json");
    private Settings settings = new();
    private System.Threading.Mutex? instance;
    private readonly VisibilityPolicy visibility = new();
    private readonly Forms.ToolStripMenuItem toggle = new(), wake = new("Wake Up"), reset = new("Reset Saved Position");
    private StartupRegistration startup = null!;
    private bool wakeRequested;
    private Overlay overlay = null!;
    private BehaviorEngine behavior = null!;
    private IAnimationPlayback animations = null!;
    private long previousTick;
    private int moves;
    private int samples;

    public App()
    {
        awareness = new(provider);
    }

    protected override void OnStartup(StartupEventArgs args)
    {
        base.OnStartup(args);
        bool smoke = Array.Exists(args.Args, argument => argument == "--smoke-test");
        if (!smoke)
        {
            instance = new(false, @"Local\ELVIN.Desktop.Companion", out bool first);
            if (!first)
            {
                Shutdown();
                return;
            }
            settings = Settings.Load(SettingsPath);
        }
        else
            settings = new(HideFullscreen: false, HideObscured: false);
        startup = new(new StartupEntry(), Environment.ProcessPath, smoke);
        behavior = new(settings.Timing ?? new());
        overlay = new Overlay(settings.SizeDip, Log);
        placement = new(provider, new(overlay.Character == null, overlay.Character?.Versions.Perch != null));
        placement.Select(settings.Placement);
        placement.Restore(settings.RestorePoint);
        animations = CreatePlayback();
        menu.Items.Add("Pause", null, (_, _) => Pause());
        menu.Items.Add("Resume", null, (_, _) => Resume());
        toggle.Click += (_, _) =>
        {
            visibility.Manual = !visibility.Manual;
            if (visibility.Manual)
                overlay.Hide();
            UpdateChecks();
            RefreshDiagnostics();
        };
        menu.Items.Add(toggle);
        wake.Click += (_, _) => wakeRequested = behavior.State != BehaviorState.Paused;
        menu.Items.Add(wake);
        menu.Items.Add("Settings…", null, (_, _) => ShowSettings());
        foreach (var mode in SettingsWindow.Modes)
            modes.DropDownItems.Add(mode.Label, null, (_, _) => SelectMode(mode.Value));
        menu.Items.Add(modes);
        place.Click += (_, _) => TogglePlacement();
        menu.Items.Add(place);
        reset.Click += (_, _) => SaveFromTray(settings with { Location = null });
        menu.Items.Add(reset);
        foreach (var color in SettingsWindow.Colors)
            appearances.DropDownItems.Add(color.Label, null, (_, _) =>
            {
                if (SaveFromTray(settings with { Appearance = color.Value }))
                    editor?.SetAppearance(color.Value);
            });
        menu.Items.Add(appearances);
        foreach (var size in SettingsWindow.Sizes)
            sizes.DropDownItems.Add(size.Label, null, (_, _) =>
            {
                if (SaveFromTray(settings with { SizeDip = size.Value }))
                    editor?.SetSize(size.Value);
            });
        menu.Items.Add(sizes);
        menu.Items.Add("Diagnostics…", null, (_, _) => ShowDiagnostics());
        menu.Items.Add("About ELVIN…", null, (_, _) => ShowAbout());
        UpdateChecks();
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => Shutdown());
        tray.ContextMenuStrip = menu;
        bool branded = RefreshTrayIcon();
        tray.Visible = true;
        timer.Tick += Tick;
        provider.Failure = Report;
        Listen(true);
        Resume();

        if (smoke)
        {
            bool disposed = false;
            tray.Disposed += (_, _) => disposed = true;
            Exit += (_, result) =>
            {
                if (!disposed || tray.Visible || tray.Icon != null) result.ApplicationExitCode = 1;
            };
            Dispatcher.InvokeAsync(() =>
            {
                var portrait = tray.Icon;
                RefreshTrayIcon();
                bool ready = branded && overlay.IsReady && tray.Visible && portrait is { Handle: not 0 } &&
                    CheckPoses() && CheckAwareness() && ReferenceEquals(portrait, tray.Icon);
                visibility.Manual = true;
                SystemChange(Suppression.Locked, true);
                SystemChange(Suppression.Suspended, true);
                SystemChange(Suppression.Locked, false);
                ready &= !overlay.IsVisible && !timer.IsEnabled;
                SystemChange(Suppression.Suspended, false);
                ready &= visibility.Manual && !overlay.IsVisible && timer.IsEnabled;
                visibility.Manual = false;
                Pause();
                SystemChange(Suppression.Locked, true);
                SystemChange(Suppression.Locked, false);
                bool paused = !timer.IsEnabled && !overlay.IsVisible && behavior.State == BehaviorState.Paused &&
                    awareness.Current.Status == WindowStatus.Paused && awareness.Current.Window == null;
                Resume();
                Shutdown(ready && paused && overlay.IsReady && timer.IsEnabled &&
                    behavior.State == BehaviorState.Following ? 0 : 1);
            }, DispatcherPriority.ApplicationIdle);
        }
    }

    private static void Log(string message)
    {
        Trace.TraceError(message);
        try
        {
            string directory = Path.GetDirectoryName(SettingsPath)!;
            Directory.CreateDirectory(directory);
            File.AppendAllText(Path.Combine(directory, "elvin.log"), $"{DateTimeOffset.Now:O} {message}{Environment.NewLine}");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Trace.TraceError(error.Message);
        }
    }

    private void ShowSettings()
    {
        if (editor == null)
        {
            editor = new SettingsWindow(settings, overlay.Character, SavePreferences, startup);
            editor.StartupChanged += RefreshDiagnostics;
            editor.Closed += (_, _) => editor = null;
            editor.Show();
        }
        if (editor.WindowState == WindowState.Minimized)
            editor.WindowState = WindowState.Normal;
        editor.Activate();
    }

    private void UpdateChecks()
    {
        toggle.Text = visibility.Manual ? "Show ELVIN" : "Hide ELVIN";
        wake.Enabled = behavior.State is BehaviorState.Sleeping or BehaviorState.Sitting;
        reset.Enabled = settings.Location != null;
        foreach (Forms.ToolStripMenuItem item in modes.DropDownItems)
            item.Checked = SettingsWindow.Modes[modes.DropDownItems.IndexOf(item)].Value == settings.Placement;
        place.Enabled = !visibility.Blocked && behavior.State != BehaviorState.Paused;
        place.Text = placement.Deadline == null ? "Place Here… (3 seconds)" : "Cancel placement";
        foreach (Forms.ToolStripMenuItem item in appearances.DropDownItems)
            item.Checked = SettingsWindow.Colors[appearances.DropDownItems.IndexOf(item)].Value == settings.Appearance;
        foreach (Forms.ToolStripMenuItem item in sizes.DropDownItems)
            item.Checked = SettingsWindow.Sizes[sizes.DropDownItems.IndexOf(item)].Value == settings.SizeDip;
    }

    private bool SelectMode(PlacementMode mode)
    {
        if (!SaveFromTray(settings with { Placement = mode }))
            return false;
        editor?.SetMode(mode);
        return true;
    }

    private void TogglePlacement()
    {
        if (placement.Deadline != null)
            placement.CancelPlacement();
        else if (placement.Mode == PlacementMode.StayHere || SelectMode(PlacementMode.StayHere))
        {
            placement.BeginPlacement(Stopwatch.GetElapsedTime(0));
            tray.ShowBalloonTip(3000, "ELVIN — Stay Here", "Move the pointer to the desired spot within 3 seconds. Reopen the tray menu to cancel.", Forms.ToolTipIcon.Info);
        }
        UpdateChecks();
        RefreshDiagnostics();
    }

    private bool SaveFromTray(Settings next)
    {
        string? error = SavePreferences(next);
        if (error != null)
            tray.ShowBalloonTip(3000, "ELVIN", error, Forms.ToolTipIcon.Warning);
        return error == null;
    }

    private string? SavePreferences(Settings next)
    {
        try
        {
            next.Save(SettingsPath);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Log($"Could not save preferences: {error.Message}");
            return "Settings were not applied. Check write access to the ELVIN settings folder and try again.";
        }

        var timing = next.Timing ?? new();
        if (timing != (settings.Timing ?? new()))
            behavior.UpdateTiming(timing);
        placement.Select(next.Placement);
        if (next.Placement != settings.Placement || next.RememberLocation != settings.RememberLocation || next.Location != settings.Location)
            placement.Restore(next.RestorePoint);
        if (next.Location != settings.Location)
            editor?.SetLocation(next.Location);
        settings = next;
        UpdateChecks();
        if (behavior.State == BehaviorState.Paused)
            RefreshDiagnostics();
        return null;
    }

    private IAnimationPlayback CreatePlayback() => overlay.Character is { Versions.Mode: PlaybackMode.Natural } character
        ? new VisualCoordinator(character.Clips, Random.Shared) : new AnimationPlayer(overlay.Character?.Clips);

    private void ShowAbout()
    {
        if (about == null)
        {
            about = new AboutWindow();
            about.Closed += (_, _) => about = null;
            about.Show();
        }
        if (about.WindowState == WindowState.Minimized)
            about.WindowState = WindowState.Normal;
        about.Activate();
    }

    private void ShowDiagnostics()
    {
        if (diagnostics == null)
        {
            diagnostics = new DiagnosticsWindow(overlay.Character?.Versions ?? default);
            diagnostics.StartPerformance(() => new(tickCount, overlay.Presentations, observations, covers,
                timer.IsEnabled ? timer.Interval.TotalMilliseconds : 0, visibility.SystemState, errors.Latest, overlay.BitmapCount));
            diagnostics.Closed += (_, _) => diagnostics = null;
            diagnostics.Show();
        }
        if (diagnostics.WindowState == WindowState.Minimized)
            diagnostics.WindowState = WindowState.Normal;
        diagnostics.Activate();
        RefreshDiagnostics();
    }

    private void RefreshDiagnostics()
    {
        if (diagnostics == null || diagnostics.WindowState == WindowState.Minimized) return;
        diagnostics.Refresh(settings, behavior.State, animations as VisualCoordinator, currentClip, awareness.Current,
            placement, visibility, startup.Status());
    }

    private bool CheckAwareness()
    {
        var probe = new Desktop.ForegroundProvider();
        var sample = probe.Read();
        if (!Desktop.TrySample(out var cursor, out _) || placement.Geometry.Desktop(probe.Displays(), settings.SizeDip, cursor, true) == null)
            return false;
        if (sample.Window is { } candidate && probe.Acquire(candidate.Id) is { } token)
        {
            var tracked = probe.Track(token);
            if (tracked.Window is { } support && placement.Geometry.Edge(support, settings.SizeDip) is { } location)
                probe.IsCovered(location);
            probe.Release();
            if (tracked.Window?.Id != token || probe.Track(token).Window != null)
                return false;
        }
        var identity = new AboutWindow();
        bool valid = identity.IsReady;
        identity.Close();
        if (!valid)
            return false;
        var view = new DiagnosticsWindow(overlay.Character?.Versions ?? default);
        view.StartPerformance(() => new(tickCount, overlay.Presentations, observations, covers, timer.Interval.TotalMilliseconds,
            visibility.SystemState, errors.Latest, overlay.BitmapCount));
        view.Refresh(settings, behavior.State, animations as VisualCoordinator, currentClip, sample, placement, visibility, startup.Status());
        view.Close();
        var draft = new SettingsWindow(settings, overlay.Character, _ => "Smoke test", startup);
        draft.SetSize(160);
        draft.SetMode(PlacementMode.StayHere);
        draft.SetAppearance(Appearance.RoyalAmethyst);
        draft.SetLocation(new(1, "test", .5, .5));
        bool synced = draft.ReadDraft(out var values) == null && values is
            { SizeDip: 160, Placement: PlacementMode.StayHere, Appearance: Appearance.RoyalAmethyst, Location.X: .5, HideFullscreen: false };
        draft.Close();
        if (!synced)
            return false;
        return sample.Window is { } window ? sample.Status == WindowStatus.Eligible && window.Bounds.IsValid &&
            window.MainMonitor.IsValid : sample.Status != WindowStatus.Eligible;
    }

    private bool CheckPoses()
    {
        if (!Desktop.TrySample(out var cursor, out var display))
            return false;
        var probe = new BehaviorEngine(new());
        var playback = CreatePlayback();
        display = display with { SizeDip = settings.SizeDip };
        var target = display.Target(cursor, settings);
        foreach (int seconds in new[] { 0, 2, 1, 12, 1, 104, 2, 0 })
        {
            var elapsed = TimeSpan.FromSeconds(seconds);
            probe.Advance(elapsed, probe.State == BehaviorState.Sleeping && seconds == 0);
            var frame = playback.Update(probe, Facing.Left, elapsed);
            if (frame is null)
                return false;
            foreach (var appearance in Enum.GetValues<Appearance>())
            {
                overlay.Present(target, display.Size, frame.Value, appearance);
                long previous = overlay.Presentations;
                if (overlay.Present(target, display.Size, frame.Value, appearance) || previous != overlay.Presentations)
                    return false;
            }
        }
        if (probe.State != BehaviorState.Curious || !overlay.IsReady ||
            playback is not VisualCoordinator { Active: AnimationId.SleepToRecline } || overlay.Character?.Versions.Perch == null)
            return false;
        var monitor = new MonitorArea(new(0, 0, 1920, 1080), new(0, 0, 1920, 1040), 144);
        var edge = placement.Geometry.Edge(new(1, new(100, 400, 900, 800), false, [monitor]), settings.SizeDip);
        return edge?.Anchor.Y == 400 && playback.Update(probe, Facing.Right, TimeSpan.Zero, edge)?.Clip.Id == AnimationId.PerchRest &&
            playback.Update(probe, Facing.Right, TimeSpan.Zero)?.Clip.Id == AnimationId.Trot;
    }

    private bool RefreshTrayIcon()
    {
        int size = Forms.SystemInformation.SmallIconSize.Width;
        var previous = tray.Icon;
        if (previous?.Width == size) return true;
        var portrait = Icon.ExtractIcon(typeof(App).Assembly.Location, 0, size);
        if (portrait == null)
        {
            if (previous == null) tray.Icon = (Icon)SystemIcons.Application.Clone();
            return false;
        }
        tray.Icon = portrait;
        previous?.Dispose();
        return true;
    }

    private void Pause()
    {
        timer.Stop();
        behavior.Pause();
        wakeRequested = false;
        visibility.Pause();
        placement.Pause();
        UpdateChecks();
        animations.Stop();
        currentClip = null;
        awareness.Clear(WindowStatus.Paused);
        RefreshDiagnostics();
        interval.Stop();
        overlay.Hide();
        tray.Text = "ELVIN — paused";
        menu.Items[0].Enabled = false;
        menu.Items[1].Enabled = true;
    }

    private void Resume()
    {
        menu.Items[0].Enabled = true;
        menu.Items[1].Enabled = false;
        tray.Text = $"ELVIN — {placement.Mode}";
        placement.Resume();
        behavior.Resume();
        UpdateChecks();
        if (!visibility.Blocked) StartClock();
    }

    private void StartClock()
    {
        previousTick = Stopwatch.GetTimestamp();
        moves = samples = 0;
        interval.Restart();
        Tick(null, EventArgs.Empty);
        timer.Start();
    }

    private void Tick(object? sender, EventArgs args)
    {
        if (visibility.Blocked || behavior.State == BehaviorState.Paused) return;
        tickCount++;
        provider.BeginTick();
        long now = Stopwatch.GetTimestamp();
        var gap = Stopwatch.GetElapsedTime(previousTick, now);
        var elapsed = DesktopRuntime.Elapsed(gap);
        var time = Stopwatch.GetElapsedTime(0, now);
        if (gap != elapsed || displayDirty && displayGate.Due(time)) Revalidate();
        Position cursor = default;
        Display display = default;
        if (placement.NeedsCursor(time) && !Desktop.TrySample(out cursor, out display))
        {
            if (overlay.IsVisible)
                overlay.Hide();
            awareness.Clear();
            Report("Cursor or display query failed; retrying");
            placement.CursorUnavailable();
            visibility.Update(null, null, awareness.Current, true, settings, provider.IsCovered);
            UpdateChecks();
            currentClip = null;
            RefreshDiagnostics();
            timer.Interval = TimeSpan.FromMilliseconds(250);
            return;
        }

        previousTick = now;
        var observation = placement.Observe(cursor);
        var before = behavior.State;
        behavior.Advance(elapsed, observation.Moved);
        if (wakeRequested)
        {
            behavior.Wake();
            wakeRequested = false;
        }
        bool fresh = awareness.Sample(time);
        if (fresh) observations++;
        bool pending = placement.Deadline != null;
        var result = placement.Step(time, elapsed, cursor, display, settings, fresh ? awareness.Current : null);
        if (pending && placement.Deadline == null && settings.RememberLocation && result is { Source: PlacementSource.FixedLocation } fixedLocation)
            SaveFromTray(settings with { Location = SavedLocation.Capture(fixedLocation) });
        visibility.Update(result, placement.Token, awareness.Current, fresh, settings, CheckCover);
        if (animations.Update(behavior, observation.Facing, elapsed, result) is not { } frame)
            return;
        if (before != behavior.State || pending && placement.Deadline == null)
            UpdateChecks();
        bool hidden = !visibility.ShouldRender;
        var targetInterval = DesktopRuntime.Interval(hidden, placement.Moving, behavior.State);
        if (timer.Interval != targetInterval) timer.Interval = targetInterval;
        samples++;
        if (hidden || result is not { } location)
        {
            if (overlay.IsVisible)
                overlay.Hide();
        }
        else
        {
            try
            {
                if (overlay.Present(location.Origin, location.Size, frame, settings.Appearance)) moves++;
            }
            catch (System.ComponentModel.Win32Exception error)
            {
                Report($"Overlay placement failed ({error.NativeErrorCode}); retrying");
                overlay.Hide();
                visibility.Invalidate();
                displayDirty = true;
                timer.Interval = WindowAwareness.Interval;
            }
        }
        currentClip = frame.Clip.Id;
        if (diagnostics != null && diagnosticGate.Due(time))
            RefreshDiagnostics();

        double seconds = interval.Elapsed.TotalSeconds;
        if (seconds >= 2)
        {
            tray.Text = $"ELVIN {behavior.State} | {samples / seconds:F0} samples/s | {moves / seconds:F0} moves/s | {Environment.WorkingSet / 1048576} MiB";
            samples = moves = 0;
            interval.Restart();
        }
    }

    protected override void OnExit(ExitEventArgs args)
    {
        Listen(false);
        timer.Stop();
        timer.Tick -= Tick;
        provider.Failure = null;
        provider.Release();
        tray.Visible = false;
        var portrait = tray.Icon;
        tray.Icon = null;
        tray.Dispose();
        portrait?.Dispose();
        menu.Dispose();
        instance?.Dispose();
        base.OnExit(args);
    }
}
