using System;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Elvin.Core;
using Elvin.Rendering;

namespace Elvin.App;

public partial class DiagnosticsWindow : Window
{
    private readonly TextBlock appearance, behavior, pose, animation, availability, bounds, size, state,
        monitor, work, eligibility, mode, source, tracking, anchor, display, reason, pending, family, artwork, canvas;
    private readonly AssetVersions versions;
    private readonly TextBlock suppression, fullscreen, obscured, saved, registration;

    internal DiagnosticsWindow(AssetVersions assets)
    {
        InitializeComponent();
        versions = assets;
        MaxHeight = SystemParameters.WorkArea.Height;
        var assembly = typeof(App).Assembly;
        var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? assembly.GetName().Version?.ToString() ?? "Unknown";
        var parts = version.Split('+', 2);
        Row(ApplicationRows, "Version").Text = parts.Length == 2
            ? $"{parts[0]}   ·   build {parts[1][..Math.Min(parts[1].Length, 12)]}" : version;
        Row(ApplicationRows, "Branding").Text = "Royal Amethyst · 7A-preview-v1";
        Row(ApplicationRows, "Playback").Text = assets.Mode switch
        {
            PlaybackMode.Natural => "Natural Animation",
            PlaybackMode.Legacy => "Legacy v3 Playback",
            _ => "Procedural Fallback"
        };
        if (assets.Mode != PlaybackMode.Natural)
        {
            Warning.Text = assets.Mode == PlaybackMode.Legacy ? "Fallback: the animation add-on could not load."
                : "Fallback: the base character could not load.";
            Warning.Visibility = Visibility.Visible;
        }
        Row(ApplicationRows, "Base / add-on").Text = $"{assets.Base ?? "Not loaded"}   /   {assets.Additions ?? "Not loaded"}";
        appearance = Row(ApplicationRows, "Appearance");
        registration = Row(ApplicationRows, "Startup entry");
        suppression = Row(ApplicationRows, "Visibility");
        fullscreen = Row(ApplicationRows, "Fullscreen");
        obscured = Row(ApplicationRows, "Obscuration");
        saved = Row(PlacementRows, "Saved position");
        behavior = Row(BehaviorRows, "Logical state");
        pose = Row(BehaviorRows, "Visual pose");
        animation = Row(BehaviorRows, "Animation");
        family = Row(BehaviorRows, "Family");
        artwork = Row(BehaviorRows, "Active artwork");
        canvas = Row(BehaviorRows, "Canvas anchor");
        Row(ApplicationRows, "Perching assets").Text = assets.Perch ?? "Unavailable · standard geometry";
        if (assets.Mode == PlaybackMode.Natural && assets.Perch == null)
        {
            Warning.Text = "Perch pack missing or invalid. Using Phase 5B artwork on windows. See elvin.log.";
            Warning.Visibility = Visibility.Visible;
        }
        availability = Row(WindowRows, "Availability");
        bounds = Row(WindowRows, "Bounds (px)");
        size = Row(WindowRows, "Size (px)");
        state = Row(WindowRows, "Window state");
        monitor = Row(WindowRows, "Main monitor");
        work = Row(WindowRows, "Work area (px)");
        eligibility = Row(WindowRows, "Edge eligibility");
        mode = Row(PlacementRows, "Mode");
        source = Row(PlacementRows, "Source");
        tracking = Row(PlacementRows, "Attachment");
        anchor = Row(PlacementRows, "Anchor (px)");
        display = Row(PlacementRows, "Display");
        reason = Row(PlacementRows, "Fallback reason");
        pending = Row(PlacementRows, "Place Here");
    }

    private static TextBlock Row(Grid grid, string title)
    {
        if (grid.ColumnDefinitions.Count == 0)
        {
            grid.ColumnDefinitions.Add(new() { Width = new GridLength(140) });
            grid.ColumnDefinitions.Add(new());
        }
        int index = grid.RowDefinitions.Count;
        grid.RowDefinitions.Add(new() { Height = GridLength.Auto });
        var label = new TextBlock { Text = title, Foreground = Brushes.DimGray };
        var value = new TextBlock { TextWrapping = TextWrapping.Wrap };
        Grid.SetColumn(value, 1);
        foreach (var cell in new[] { label, value })
        {
            cell.Margin = new Thickness(0, 2, 0, 2);
            Grid.SetRow(cell, index);
            grid.Children.Add(cell);
        }
        return value;
    }

    internal void Refresh(Settings preferences, BehaviorState logical, VisualCoordinator? visual,
        AnimationId? clip, WindowSample sample, PlacementCoordinator placement, VisibilityPolicy policy, StartupStatus startup)
    {
        registration.Text = startup.ToString();
        suppression.Text = policy.Reasons == Suppression.Visible ? "Visible" : $"Hidden · {policy.Reasons}";
        fullscreen.Text = $"Hide: {preferences.HideFullscreen} · " + (policy.Paused || placement.Current == null ? "Not sampled" : policy.Fullscreen ? "Detected" : "Clear");
        obscured.Text = $"Hide: {preferences.HideObscured} · " + (placement.Token == null || !preferences.HideObscured ? "Not sampled" : policy.Obscured ? "Covered" : "Clear");
        saved.Text = $"Remember: {preferences.RememberLocation} · " + (preferences.Location == null ? "None" : $"Available · {placement.Restoration}");
        mode.Text = Array.Find(SettingsWindow.Modes, choice => choice.Value == placement.Mode)?.Label;
        source.Text = placement.Current?.Source switch
        {
            PlacementSource.Cursor => "Cursor",
            PlacementSource.WindowAnchor => "Window anchor",
            PlacementSource.DesktopFallback => "Desktop fallback",
            PlacementSource.FixedLocation => "Fixed location",
            _ => "Hidden"
        };
        tracking.Text = placement.Token is { } token ? $"Available · eligible · token {token}" : "Not attached";
        anchor.Text = placement.Current is { } location ? $"({location.Anchor.X:F0}, {location.Anchor.Y:F0})" : "—";
        display.Text = placement.Current?.Monitor is { } area ? $"({area.Bounds.Left}, {area.Bounds.Top}) · {area.Dpi} DPI" : "—";
        reason.Text = placement.Reason ?? "—";
        pending.Text = placement.Deadline is { } due ? $"Pending · {Math.Max(0, (due - System.Diagnostics.Stopwatch.GetElapsedTime(0)).TotalSeconds):F1} s" : "Not pending";
        string color = preferences.Appearance == Appearance.Original ? "Original" : "Royal Amethyst";
        appearance.Text = $"{color}   ·   {preferences.SizeDip} DIP";
        behavior.Text = logical.ToString();
        animation.Text = clip?.ToString() ?? "Stopped";
        var current = visual?.Family ?? AnimationFamily.Standard;
        family.Text = current.ToString();
        artwork.Text = clip switch
        {
            null => "Stopped",
            _ when current == AnimationFamily.WindowPerch => versions.Perch,
            AnimationId.Trot or AnimationId.Rest or AnimationId.Blink or AnimationId.Breathe or AnimationId.Alert => versions.Base ?? "Procedural",
            _ => versions.Additions
        };
        canvas.Text = $"(192, {PlacementGeometry.AnchorY(current)})";
        pose.Text = clip == null ? "Hidden" : visual == null ? $"{logical} (direct playback)" : visual.Active switch
        {
            AnimationId.ReclineToSit => "Recline → Sit",
            AnimationId.ReclineToSleep => "Recline → Sleep",
            AnimationId.SitToRecline => "Sit → Recline",
            AnimationId.SleepToRecline => "Sleep → Recline",
            AnimationId.PerchFallAsleep => "Perch rest → sleep",
            AnimationId.PerchWake => "Perch sleep → rest",
            _ when current == AnimationFamily.WindowPerch => visual.Pose == VisualPose.Sleep ? "Perch sleep" : "Perch rest",
            _ => visual.Pose.ToString()
        };
        if (sample.Window is not { } window)
        {
            availability.Text = sample.Status switch
            {
                WindowStatus.Paused => "Paused — sampling stopped",
                WindowStatus.OwnWindow => "Unavailable — ELVIN has focus",
                WindowStatus.Shell => "Unavailable — desktop or taskbar",
                WindowStatus.Unavailable => "Unavailable",
                _ => $"Unavailable — {sample.Status}"
            };
            bounds.Text = size.Text = state.Text = monitor.Text = work.Text = "—";
            eligibility.Text = "Not eligible";
            return;
        }
        availability.Text = $"Available   ·   window {window.Id}";
        bounds.Text = Format(window.Bounds);
        size.Text = $"{window.Bounds.Width} × {window.Bounds.Height}";
        state.Text = window.Maximized ? "Visible · maximized" : window.CoversMonitor ? "Visible · covers monitor" : "Visible · restored";
        var main = window.MainMonitor;
        monitor.Text = $"({main.Bounds.Left}, {main.Bounds.Top}) · {main.Dpi} DPI ({main.Scale:P0})" +
            (window.Monitors.Count > 1 ? $" · spans {window.Monitors.Count} displays" : "");
        work.Text = Format(main.WorkArea);
        eligibility.Text = placement.Geometry.Edge(window, preferences.SizeDip) != null ? "Eligible · space above" : "Eligible · no room above";
    }

    private static string Format(PixelBounds rect) => $"({rect.Left}, {rect.Top}) → ({rect.Right}, {rect.Bottom})";
    private void CloseView(object sender, RoutedEventArgs args) => Close();
}
