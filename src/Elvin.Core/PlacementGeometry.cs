namespace Elvin.Core;

public enum PlacementSource { Cursor, WindowAnchor, DesktopFallback, FixedLocation }

public readonly record struct Placement(Position Origin, int Size, MonitorArea Monitor, PlacementSource Source,
    AnimationFamily Family = AnimationFamily.Standard)
{
    public Position Anchor => new(Origin.X + Math.Round(Size / 2d), Origin.Y + PlacementGeometry.AnchorOffset(Family, Size));
}

public sealed class PlacementGeometry(bool fullCanvas = false, bool perchAvailable = false)
{
    public static readonly PixelBounds Sprite = new(12, 110, 372, 359);
    public static readonly PixelBounds PerchSprite = new(11, 11, 373, 373);
    public static int AnchorY(AnimationFamily family) => family == AnimationFamily.WindowPerch ? 267 : 340;
    internal static double AnchorOffset(AnimationFamily family, int size) => Math.Round(size * (AnchorY(family) / 384d));

    public Placement? Edge(WindowSnapshot window, int dip, PixelBounds? preferred = null)
    {
        foreach (var monitor in window.Monitors.OrderByDescending(area => area.Bounds == preferred))
        {
            if (window.Bounds.Intersect(monitor.WorkArea) is not { } visible)
                continue;
            var request = new Position(visible.Left + visible.Width / 2d, window.Bounds.Top);
            if (Fit(monitor, dip, request, PlacementSource.WindowAnchor, visible) is { } result)
                return result;
        }
        return null;
    }

    public Placement? Desktop(IReadOnlyList<MonitorArea> monitors, int dip, Position preferred, bool fixedLocation)
    {
        foreach (var monitor in monitors.Where(area => area.IsValid).OrderBy(area => Distance(area.Bounds, preferred)))
        {
            var work = monitor.WorkArea;
            var request = fixedLocation ? preferred : new Position(work.Left + work.Width / 2d, work.Bottom - 12 * monitor.Scale);
            var source = fixedLocation ? PlacementSource.FixedLocation : PlacementSource.DesktopFallback;
            if (Fit(monitor, dip, request, source, work) is { } result)
                return result;
        }
        return null;
    }

    private static double Distance(PixelBounds bounds, Position point)
    {
        double horizontal = point.X - Math.Clamp(point.X, bounds.Left, bounds.Right - 1);
        double vertical = point.Y - Math.Clamp(point.Y, bounds.Top, bounds.Bottom - 1);
        return horizontal * horizontal + vertical * vertical;
    }

    private Placement? Fit(MonitorArea monitor, int dip, Position request, PlacementSource source, PixelBounds support)
    {
        int size = (int)Math.Round(dip * monitor.Scale);
        if (!monitor.IsValid || size <= 0)
            return null;
        int Margin(int pixels) => fullCanvas ? 0 : Math.Max(0, (int)Math.Floor(size * (pixels / 384d)) - 1);
        bool perch = source == PlacementSource.WindowAnchor && perchAvailable && !fullCanvas;
        var family = perch ? AnimationFamily.WindowPerch : AnimationFamily.Standard;
        var envelope = perch ? PerchSprite : Sprite;
        double left = (double)support.Left - Margin(envelope.Left);
        double right = (double)support.Right - size + Margin(384 - envelope.Right);
        double top = (double)monitor.WorkArea.Top - Margin(envelope.Top);
        double bottom = (double)monitor.WorkArea.Bottom - size + Margin(384 - envelope.Bottom);
        double originY = Math.Round(request.Y) - AnchorOffset(family, size);
        if (left > right || top > bottom || source == PlacementSource.WindowAnchor && (originY < top || originY > bottom))
            return null;
        double originX = Math.Clamp(Math.Round(request.X) - Math.Round(size / 2d), left, right);
        return new(new(originX, Math.Clamp(originY, top, bottom)), size, monitor, source, family);
    }
}
