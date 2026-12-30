namespace Elvin.Core;

public interface IPlacementProvider
{
    long? Acquire(long candidate);
    WindowSample Track(long token);
    void Release();
    IReadOnlyList<MonitorArea> Displays();
}

public sealed class PlacementCoordinator(IPlacementProvider provider, PlacementGeometry geometry)
{
    private Follower follower = new();
    private CursorActivity activity = new();
    private Position? preferred;
    private SavedLocation? fixedPoint;
    public string Restoration { get; private set; } = "Not requested";

    public void Restore(SavedLocation? saved)
    {
        fixedPoint = saved is { Valid: true } ? saved : null;
        Restoration = fixedPoint == null ? "Not requested" : "Pending";
        nextRead = TimeSpan.Zero;
    }
    private TimeSpan nextRead, nextAcquire;
    private int lastSize;
    private bool paused;
    public PlacementMode Mode { get; private set; }
    public Placement? Current { get; private set; }
    public long? Token { get; private set; }
    public TimeSpan? Deadline { get; private set; }
    public string? Reason { get; private set; }
    public bool Moving { get; private set; }
    public PlacementGeometry Geometry => geometry;

    public void Select(PlacementMode mode)
    {
        if (mode == Mode)
            return;
        preferred = Current?.Anchor ?? preferred;
        Mode = mode;
        Reset();
    }

    public void Pause()
    {
        paused = true;
        Reset();
    }

    public void Resume() => paused = false;

    public void Revalidate()
    {
        Current = null;
        Moving = false;
        nextRead = TimeSpan.Zero;
        follower = new();
        activity = new();
    }

    private void Reset()
    {
        provider.Release();
        Token = null;
        Current = null;
        Deadline = null;
        Reason = null;
        Moving = false;
        nextRead = nextAcquire = TimeSpan.Zero;
        follower = new();
        activity = new();
    }

    public void BeginPlacement(TimeSpan now)
    {
        if (!paused && Mode == PlacementMode.StayHere)
            Deadline = now + TimeSpan.FromSeconds(3);
    }

    public void CancelPlacement() => Deadline = null;

    public bool NeedsCursor(TimeSpan now) => !paused &&
        (Mode == PlacementMode.FollowCursor || preferred == null && fixedPoint == null || now >= Deadline);

    public void CursorUnavailable()
    {
        CancelPlacement();
        Current = null;
        Reason = "Pointer unavailable";
        nextRead = TimeSpan.Zero;
    }

    public Activity Observe(Position cursor) => Mode == PlacementMode.FollowCursor && !paused
        ? activity.Observe(cursor) : new(false, Facing.Right);

    public Placement? Step(TimeSpan now, TimeSpan elapsed, Position cursor, Display display, Settings settings,
        WindowSample? freshForeground)
    {
        if (paused)
            return null;
        int dip = settings.SizeDip;
        if (Mode == PlacementMode.FollowCursor)
        {
            Reason = null;
            display = display with { SizeDip = dip };
            if (display.Size <= 0 || (long)display.Right - display.Left < display.Size || (long)display.Bottom - display.Top < display.Size)
            {
                Reason = "Display cannot fit character";
                return Current = null;
            }
            var target = display.Target(cursor, settings);
            var position = follower.Step(display, target, elapsed.TotalSeconds, settings.Responsiveness);
            Moving = position != target;
            var bounds = new PixelBounds(display.Left, display.Top, display.Right, display.Bottom);
            return Current = new Placement(position, display.Size, new(bounds, bounds, (uint)Math.Round(display.Scale * 96)), PlacementSource.Cursor);
        }

        if (Deadline is { } due && now >= due)
        {
            Restore(null);
            preferred = cursor;
            Deadline = null;
            nextRead = now;
        }
        bool resized = lastSize != dip;
        lastSize = dip;
        if (Token is { } token)
        {
            if (!resized && now < nextRead)
                return Current;
            var tracked = provider.Track(token);
            if (tracked.Window is { } window && geometry.Edge(window, dip, Current?.Monitor.Bounds) is { } edge)
                return Attach(edge, token, now);
            provider.Release();
            Token = null;
            Reason = tracked.Window == null ? $"Attachment lost: {tracked.Status}" : "Edge no longer fits";
            nextAcquire = now + TimeSpan.FromMilliseconds(500);
            nextRead = now;
        }
        if (Mode == PlacementMode.DesktopCompanion && now >= nextAcquire && freshForeground is { } sample)
        {
            if (sample.Window is { } candidate && geometry.Edge(candidate, dip) is { } anchor)
            {
                if (provider.Acquire(candidate.Id) is { } acquired)
                    return Attach(anchor, acquired, now);
                Reason = "Foreground changed";
            }
            else
                Reason = sample.Window == null ? $"Foreground: {sample.Status}" : "Insufficient edge space";
        }
        if (!resized && now < nextRead)
            return Current;
        nextRead = now + WindowAwareness.Interval;
        preferred ??= cursor;
        var displays = provider.Displays();
        if (Mode == PlacementMode.StayHere && fixedPoint != null)
        {
            Current = fixedPoint.Restore(geometry, displays, dip);
            Restoration = Current == null ? "No usable display" : fixedPoint.Device != null && Current.Value.Monitor.Device == fixedPoint.Device
                ? "Restored" : "Fallback display";
        }
        else
            Current = geometry.Desktop(displays, dip, preferred.Value, Mode == PlacementMode.StayHere);
        if (Current is { } placement)
        {
            preferred = placement.Anchor;
            if (Mode == PlacementMode.StayHere)
                Reason = null;
            else if (Reason is null or "No usable work area" or "Pointer unavailable")
                Reason = "Waiting for foreground";
        }
        else
            Reason = "No usable work area";
        return Current;
    }

    private Placement Attach(Placement edge, long token, TimeSpan now)
    {
        nextRead = now + TimeSpan.FromMilliseconds(50);
        Token = token;
        Reason = null;
        preferred = edge.Anchor;
        Current = edge;
        return edge;
    }
}
