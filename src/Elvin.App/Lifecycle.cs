using System;
using System.Diagnostics;
using Elvin.Core;
using Microsoft.Win32;

namespace Elvin.App;

public partial class App
{
    private bool listening, displayDirty;
    private readonly ErrorHistory errors = new();
    private readonly SampleGate displayGate = new(WindowAwareness.Interval);
    private readonly SampleGate diagnosticGate = new(TimeSpan.FromSeconds(1));
    private long tickCount, observations, covers;

    private void Listen(bool enabled)
    {
        if (enabled == listening) return;
        listening = enabled;
        if (enabled)
        {
            SystemEvents.PowerModeChanged += PowerChanged;
            SystemEvents.SessionSwitch += SessionChanged;
            SystemEvents.DisplaySettingsChanged += DisplayChanged;
            SystemEvents.UserPreferenceChanged += PreferencesChanged;
            overlay.DpiChanged += DisplayChanged;
        }
        else
        {
            SystemEvents.PowerModeChanged -= PowerChanged;
            SystemEvents.SessionSwitch -= SessionChanged;
            SystemEvents.DisplaySettingsChanged -= DisplayChanged;
            SystemEvents.UserPreferenceChanged -= PreferencesChanged;
            overlay.DpiChanged -= DisplayChanged;
        }
    }

    private void Post(Action action) => Dispatcher.InvokeAsync(() => { if (listening) action(); },
        System.Windows.Threading.DispatcherPriority.Send);

    private void PowerChanged(object sender, PowerModeChangedEventArgs args)
    {
        if (args.Mode is PowerModes.Suspend or PowerModes.Resume)
            Post(() => SystemChange(Suppression.Suspended, args.Mode == PowerModes.Suspend));
    }

    private void SessionChanged(object sender, SessionSwitchEventArgs args)
    {
        if (args.Reason is SessionSwitchReason.SessionLock or SessionSwitchReason.SessionUnlock)
            Post(() => SystemChange(Suppression.Locked, args.Reason == SessionSwitchReason.SessionLock));
    }

    private void PreferencesChanged(object sender, UserPreferenceChangedEventArgs args)
    {
        if (args.Category is UserPreferenceCategory.Desktop or UserPreferenceCategory.General or UserPreferenceCategory.Window)
            DisplayChanged(sender, args);
    }

    private void DisplayChanged(object? sender, EventArgs args) => Post(() =>
    {
        displayDirty = true;
        RefreshTrayIcon();
    });

    private void SystemChange(Suppression reason, bool active)
    {
        if (!visibility.SetSystem(reason, active)) return;
        timer.Stop();
        interval.Stop();
        placement.CancelPlacement();
        Revalidate();
        UpdateChecks();
        if (visibility.Blocked || behavior.State == BehaviorState.Paused)
        {
            if (overlay.IsVisible) overlay.Hide();
            RefreshDiagnostics();
            return;
        }
        StartClock();
    }

    private void Revalidate()
    {
        awareness.Clear(behavior.State == BehaviorState.Paused ? WindowStatus.Paused : WindowStatus.Unavailable);
        placement.Revalidate();
        overlay.InvalidatePlacement();
        displayDirty = false;
    }

    private bool CheckCover(Placement location)
    {
        covers++;
        return provider.IsCovered(location);
    }

    private void Report(string category)
    {
        if (errors.Report(category, Stopwatch.GetElapsedTime(0)) && instance != null) Log(category);
    }
}
