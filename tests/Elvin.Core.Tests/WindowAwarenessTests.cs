using Elvin.Core;
using Elvin.Rendering;
using Xunit;

namespace Elvin.Core.Tests;

public class WindowAwarenessTests
{
    private static readonly MonitorArea Left = new(new(-1920, -200, 0, 880), new(-1920, -200, 0, 840), 144);
    private static readonly MonitorArea Right = new(new(0, 0, 1920, 1080), new(0, 40, 1920, 1080), 96);
    private static readonly WindowSnapshot Spanning = new(1, new(-900, 100, 600, 950), false, [Left, Right]);

    private sealed class Provider : IForegroundProvider
    {
        public WindowSample Result = WindowSample.From(Spanning);
        public int Reads;
        public WindowSample Read()
        {
            Reads++;
            return Result;
        }
    }

    [Fact]
    public void SignedEdgesMeetAtExclusiveBoundaries()
    {
        var rect = Spanning.Bounds;
        Assert.Equal(1500, rect.Width);
        Assert.Equal(850, rect.Height);
        Assert.Equal(new Edge(new(-900, 100), new(600, 100)), rect.TopEdge);
        Assert.Equal(new Edge(new(-900, 950), new(600, 950)), rect.BottomEdge);
        Assert.Equal(new Edge(rect.TopLeft, rect.BottomLeft), rect.LeftEdge);
        Assert.Equal(new Edge(rect.TopRight, rect.BottomRight), rect.RightEdge);
        Assert.Null(Left.Bounds.Intersect(Right.Bounds));
    }

    [Fact]
    public void WorkAreasAreClippedSeparatelyAndFitUsesLocalDpi()
    {
        Assert.Equal(new PixelBounds(-900, 100, 0, 840), Spanning.Bounds.Intersect(Left.WorkArea));
        Assert.Equal(new PixelBounds(0, 100, 600, 950), Spanning.Bounds.Intersect(Right.WorkArea));
        Assert.True(Spanning.HasTopSpace(192));
        Assert.False(Spanning.HasTopSpace(201));
        Assert.False((Spanning with { Bounds = new(-10, 100, 600, 500) }).HasTopSpace(96));
        Assert.True((Spanning with { Bounds = new(-10, 136, 600, 500) }).HasTopSpace(96));
    }

    [Fact]
    public void FullscreenAndMaximizedRemainEligibleButMayLackClearance()
    {
        var full = new WindowSnapshot(2, Left.Bounds, false, [Left]);
        Assert.True(full.CoversMonitor);
        Assert.False(full.HasTopSpace(96));
        var maximized = full with { Bounds = Left.WorkArea, Maximized = true };
        Assert.Equal(WindowStatus.Eligible, WindowSample.From(maximized).Status);
        Assert.False(maximized.HasTopSpace(96));
        Assert.False(maximized.CoversMonitor);
    }

    [Theory]
    [InlineData(0, 0, 0, 20)]
    [InlineData(1, 1, 2, 1)]
    [InlineData(3, 2, 1, 4)]
    [InlineData(1, 4, 2, 3)]
    [InlineData(int.MinValue, 0, int.MaxValue, 30)]
    public void UnusableBoundsNeverEscape(int left, int top, int right, int bottom)
    {
        var sample = WindowSample.From(Spanning with { Bounds = new(left, top, right, bottom) });
        Assert.Equal(WindowStatus.InvalidBounds, sample.Status);
        Assert.Null(sample.Window);
    }

    [Fact]
    public void MissingMonitorOffscreenAndMissingScaleAreUnavailable()
    {
        Assert.Null(WindowSample.From(Spanning with { Monitors = [] }).Window);
        Assert.Null(WindowSample.From(Spanning with { Id = 0 }).Window);
        Assert.Null(WindowSample.From(Spanning with { Monitors = [Left with { Dpi = 0 }] }).Window);
        Assert.Null(WindowSample.From(Spanning with { Bounds = new(0, 0, 100, 40) }).Window);
    }

    [Theory]
    [InlineData(true, false, true, false, false, WindowStatus.OwnWindow)]
    [InlineData(false, true, true, false, false, WindowStatus.Shell)]
    [InlineData(false, false, false, false, false, WindowStatus.Hidden)]
    [InlineData(false, false, false, true, false, WindowStatus.Minimized)]
    [InlineData(false, false, true, false, true, WindowStatus.Cloaked)]
    [InlineData(false, false, true, false, false, WindowStatus.Eligible)]
    public void EligibilityIsExplicit(bool own, bool shell, bool visible, bool minimized, bool cloaked, WindowStatus expected)
    {
        Assert.Equal(expected, WindowSample.Classify(own, shell, visible, minimized, cloaked));
    }

    [Fact]
    public void ThrottlesWithoutCatchUpAndResumesWithFreshData()
    {
        var provider = new Provider();
        var tracker = new WindowAwareness(provider);
        Assert.True(tracker.Sample(TimeSpan.Zero));
        for (int index = 0; index < 250; index++)
            Assert.False(tracker.Sample(TimeSpan.FromMilliseconds(index)));
        Assert.True(tracker.Sample(TimeSpan.FromMilliseconds(250)));
        Assert.True(tracker.Sample(TimeSpan.FromHours(1)));
        Assert.Equal(3, provider.Reads);
        tracker.Clear(WindowStatus.Paused);
        Assert.Null(tracker.Current.Window);
        Assert.Equal(WindowStatus.Paused, tracker.Current.Status);
        provider.Result = default;
        Assert.True(tracker.Sample(TimeSpan.FromHours(1)));
        Assert.Equal(WindowStatus.Unavailable, tracker.Current.Status);
    }

    [Fact]
    public void DetectsIdentityMoveResizeStateDpiAndDisappearanceWithoutDuplicates()
    {
        var provider = new Provider();
        var tracker = new WindowAwareness(provider);
        int changes = 0;
        tracker.Changed += _ => changes++;
        void Observe(WindowSample sample)
        {
            provider.Result = sample;
            tracker.Sample(TimeSpan.FromSeconds(provider.Reads));
        }
        var current = Spanning;
        Observe(WindowSample.From(current));
        Observe(WindowSample.From(current with { Monitors = [Left, Right] }));
        Assert.Equal(1, changes);
        Observe(WindowSample.From(current = current with { Id = 2 }));
        Observe(WindowSample.From(current = current with { Bounds = new(-890, 100, 610, 950) }));
        Observe(WindowSample.From(current = current with { Bounds = new(-890, 100, 620, 950) }));
        Observe(WindowSample.From(current = current with { Maximized = true }));
        Observe(WindowSample.From(current with { Monitors = [Left with { Dpi = 192 }, Right] }));
        Assert.Equal(6, changes);
        Observe(WindowSample.Unavailable(WindowStatus.Minimized));
        Assert.Null(tracker.Current.Window);
        Observe(WindowSample.From(current));
        Observe(default);
        Assert.Null(tracker.Current.Window);
        Observe(default);
        Assert.Equal(9, changes);
    }

    [Theory]
    [InlineData(null, null, PlaybackMode.Procedural)]
    [InlineData("3.0-preview", null, PlaybackMode.Legacy)]
    [InlineData("3.0-preview", "4B.1-preview-v2", PlaybackMode.Natural)]
    public void ModeReflectsLoadedPacks(string? baseVersion, string? addon, PlaybackMode expected)
    {
        Assert.Equal(expected, new AssetVersions(baseVersion, addon).Mode);
    }
}
