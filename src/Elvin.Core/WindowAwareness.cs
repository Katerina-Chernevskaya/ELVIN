namespace Elvin.Core;

public readonly record struct Edge(Position Start, Position End);

public readonly record struct PixelBounds(int Left, int Top, int Right, int Bottom)
{
    public long Width => (long)Right - Left;
    public long Height => (long)Bottom - Top;
    public bool IsValid => Width is > 0 and <= int.MaxValue && Height is > 0 and <= int.MaxValue;
    public Position TopLeft => new(Left, Top);
    public Position TopRight => new(Right, Top);
    public Position BottomLeft => new(Left, Bottom);
    public Position BottomRight => new(Right, Bottom);
    public Edge TopEdge => new(TopLeft, TopRight);
    public Edge BottomEdge => new(BottomLeft, BottomRight);
    public Edge LeftEdge => new(TopLeft, BottomLeft);
    public Edge RightEdge => new(TopRight, BottomRight);

    public PixelBounds? Intersect(PixelBounds other)
    {
        var overlap = new PixelBounds(Math.Max(Left, other.Left), Math.Max(Top, other.Top),
            Math.Min(Right, other.Right), Math.Min(Bottom, other.Bottom));
        return IsValid && other.IsValid && overlap.IsValid ? overlap : null;
    }
}

public readonly record struct MonitorArea(PixelBounds Bounds, PixelBounds WorkArea, uint Dpi, string? Device = null)
{
    public double Scale => Dpi / 96d;
    public bool IsValid => Dpi > 0 && Bounds.Intersect(WorkArea) == WorkArea;
}

public enum WindowStatus { Unavailable, Eligible, OwnWindow, Shell, Hidden, Minimized, Cloaked, InvalidBounds, OffScreen, Paused }

public sealed record WindowSnapshot(long Id, PixelBounds Bounds, bool Maximized, IReadOnlyList<MonitorArea> Monitors)
{
    public MonitorArea MainMonitor => Monitors[0];
    public bool CoversMonitor => Monitors.Any(area => Bounds.Intersect(area.Bounds) == area.Bounds);

    public bool HasTopSpace(int sizeDip) => sizeDip > 0 && Monitors.Any(area =>
    {
        double size = Math.Ceiling(sizeDip * area.Scale);
        return Bounds.Intersect(area.WorkArea) is { } visible && visible.Width >= size &&
            (long)Bounds.Top - area.WorkArea.Top >= size;
    });
}

public readonly record struct WindowSample
{
    public WindowStatus Status { get; }
    public WindowSnapshot? Window { get; }

    private WindowSample(WindowStatus status, WindowSnapshot? window) => (Status, Window) = (status, window);

    public static WindowSample Unavailable(WindowStatus reason = WindowStatus.Unavailable) =>
        new(reason == WindowStatus.Eligible ? WindowStatus.Unavailable : reason, null);

    public static WindowStatus Classify(bool own, bool shell, bool visible, bool minimized, bool cloaked) =>
        own ? WindowStatus.OwnWindow : shell ? WindowStatus.Shell : minimized ? WindowStatus.Minimized :
        !visible ? WindowStatus.Hidden : cloaked ? WindowStatus.Cloaked : WindowStatus.Eligible;

    public static WindowSample From(WindowSnapshot window)
    {
        if (window.Id <= 0 || !window.Bounds.IsValid)
            return Unavailable(WindowStatus.InvalidBounds);
        if (window.Monitors.Count == 0 || window.Monitors.Any(area => !area.IsValid) ||
            !window.Monitors.Any(area => window.Bounds.Intersect(area.WorkArea) != null))
            return Unavailable(WindowStatus.OffScreen);
        return new(WindowStatus.Eligible, window);
    }
}

public interface IForegroundProvider
{
    WindowSample Read();
}

public sealed class WindowAwareness(IForegroundProvider provider)
{
    public static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(250);
    private TimeSpan? last;
    public WindowSample Current { get; private set; }
    public event Action<WindowSample>? Changed;

    public bool Sample(TimeSpan now)
    {
        if (last is { } previous && now - previous < Interval)
            return false;
        last = now;
        Set(provider.Read());
        return true;
    }

    public void Clear(WindowStatus reason = WindowStatus.Unavailable)
    {
        last = null;
        Set(WindowSample.Unavailable(reason));
    }

    private void Set(WindowSample next)
    {
        var before = Current.Window;
        var after = next.Window;
        if (Current.Status == next.Status && before?.Id == after?.Id && before?.Bounds == after?.Bounds &&
            before?.Maximized == after?.Maximized && (before == null || before.Monitors.SequenceEqual(after!.Monitors)))
            return;
        Current = next;
        Changed?.Invoke(next);
    }
}
