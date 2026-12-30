namespace Elvin.Core;

[Flags]
public enum Suppression { Visible = 0, Manual = 1, Paused = 2, Fullscreen = 4, Obscured = 8, NoPlacement = 16, Locked = 32, Suspended = 64 }

public readonly record struct Layer(bool Support, WindowStatus Status, PixelBounds Bounds);

public static class Occlusion
{
    public static PixelBounds Footprint(Placement location)
    {
        var sprite = location.Family == AnimationFamily.WindowPerch ? PlacementGeometry.PerchSprite : PlacementGeometry.Sprite;
        int Scale(double origin, int coordinate) => (int)Math.Round(origin + location.Size * coordinate / 384d);
        return new PixelBounds(Scale(location.Origin.X, sprite.Left), Scale(location.Origin.Y, sprite.Top),
            Scale(location.Origin.X, sprite.Right), Scale(location.Origin.Y, sprite.Bottom));
    }

    public static bool Covered(Placement location, IEnumerable<Layer> frontToBack)
    {
        if (location.Source != PlacementSource.WindowAnchor)
            return false;
        var footprint = Footprint(location);
        bool covered = false;
        foreach (var layer in frontToBack)
        {
            if (layer.Support)
                return covered;
            if (layer.Status == WindowStatus.Eligible && footprint.Intersect(layer.Bounds) is { } overlap &&
                (overlap.Width * overlap.Height >= footprint.Width * footprint.Height * 0.15 ||
                 overlap.Top <= location.Anchor.Y && overlap.Bottom > location.Anchor.Y && overlap.Width >= footprint.Width / 3d))
                covered = true;
        }
        return false;
    }
}

public sealed class VisibilityPolicy
{
    public bool Manual { get; set; }
    public Suppression SystemState { get; private set; }
    public bool Blocked => SystemState != Suppression.Visible;

    public bool SetSystem(Suppression reason, bool active)
    {
        if (reason is not (Suppression.Locked or Suppression.Suspended))
            throw new ArgumentOutOfRangeException(nameof(reason));
        var prior = SystemState;
        SystemState = active ? prior | reason : prior & ~reason;
        if (prior == SystemState) return false;
        Invalidate();
        return true;
    }
    public bool Paused { get; private set; }
    public bool Fullscreen { get; private set; }
    public bool Obscured { get; private set; }
    public bool ShouldRender => Reasons == Suppression.Visible;
    private bool safe, suppressCover, suppressFull;
    private long? attachment;
    private PixelBounds? monitor;

    public Suppression Reasons => SystemState | (Manual ? Suppression.Manual : 0) | (Paused ? Suppression.Paused : 0) |
        (!safe && !Paused && !Blocked ? Suppression.NoPlacement : 0) | (suppressFull ? Suppression.Fullscreen : 0) |
        (suppressCover ? Suppression.Obscured : 0);

    public void Pause()
    {
        Paused = true;
        Invalidate();
    }

    public void Invalidate()
    {
        safe = false;
        monitor = null;
        attachment = null;
        Fullscreen = Obscured = suppressCover = suppressFull = false;
    }

    public void Update(Placement? location, long? token, WindowSample foreground, bool fresh, Settings settings,
        Func<Placement, bool> checkCover)
    {
        Paused = false;
        safe = location != null;
        var bounds = location?.Monitor.Bounds;
        if (monitor != bounds || !settings.HideFullscreen)
            suppressFull = false;
        if (fresh || monitor != bounds)
        {
            bool full = bounds is { } screen && foreground.Window?.Bounds.Intersect(screen) == screen;
            suppressFull = settings.HideFullscreen && (full || monitor == bounds && Fullscreen);
            Fullscreen = full;
            monitor = bounds;
        }
        if (location is not { Source: PlacementSource.WindowAnchor } edge || token == null || !settings.HideObscured)
        {
            attachment = null;
            Obscured = suppressCover = false;
            return;
        }
        if (attachment != token)
        {
            attachment = token;
            Obscured = suppressCover = false;
        }
        if (!fresh)
            return;
        bool covered = checkCover(edge);
        if (Obscured == covered)
            suppressCover = covered;
        Obscured = covered;
    }
}
