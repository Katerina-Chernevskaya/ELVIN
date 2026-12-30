using Elvin.Core;
using Elvin.Rendering;
using Xunit;

namespace Elvin.Core.Tests;

public class PlacementTests
{
    private static readonly MonitorArea Main = new(new(0, 0, 1920, 1080), new(0, 40, 1920, 1080), 96);
    private static readonly MonitorArea Left = new(new(-1600, -200, 0, 1000), new(-1560, -200, 0, 960), 144);
    private static readonly WindowSnapshot First = new(1, new(100, 300, 900, 800), false, [Main]);
    private static readonly WindowSnapshot Other = new(2, new(-900, 100, -400, 800), false, [Left]);
    private static readonly string Root = Path.Combine(AppContext.BaseDirectory, "assets", "character");

    private sealed class Provider : IPlacementProvider
    {
        public MonitorArea[] Areas = [Main, Left];
        public WindowSample Sample = WindowSample.From(First);
        public int Reads, Scans, Acquired;
        public long? Active;
        public long? Acquire(long candidate)
        {
            Acquired++;
            return Active = candidate + 100;
        }
        public WindowSample Track(long token)
        {
            Reads++;
            return token == Active ? Sample : WindowSample.Unavailable();
        }
        public void Release() => Active = null;
        public IReadOnlyList<MonitorArea> Displays()
        {
            Scans++;
            return Areas;
        }
    }

    private readonly Provider provider = new();
    private readonly PlacementGeometry geometry = new();
    private readonly PlacementCoordinator coordinator;
    private static readonly Display Screen = new(0, 0, 1920, 1080, 1);

    [Fact]
    public void DisplayRemovalAndReturnRetainNormalizedPointAndRecomputeScale()
    {
        var point = new SavedLocation(1, "left", .5, .5);
        coordinator.Select(PlacementMode.StayHere);
        coordinator.Restore(point);
        provider.Areas = [Left with { Device = "left" }];
        Assert.Equal(192, Step(0)?.Size);
        provider.Areas = [Main];
        coordinator.Revalidate();
        Assert.Equal(Main, Step(1)?.Monitor);
        Assert.Equal("Fallback display", coordinator.Restoration);
        provider.Areas = [Main, Left with { Device = "left", Dpi = 192, WorkArea = new(-1600, -100, 0, 900) }];
        coordinator.Revalidate();
        var returned = Step(2)!.Value;
        Assert.Equal(256, returned.Size);
        Assert.Equal(new Position(-800, 400), returned.Anchor);
        Assert.Equal(point, SavedLocation.Capture(returned));
    }

    [Fact]
    public void RevalidationTracksPriorIdentityBeforeConsideringForeground()
    {
        var original = Step(0, First);
        coordinator.Revalidate();
        Assert.Null(coordinator.Current);
        Assert.Equal(original, Step(1, Other));
        Assert.Equal(1, provider.Reads);
        provider.Active = null;
        coordinator.Revalidate();
        Assert.Equal(PlacementSource.DesktopFallback, Step(2, Other)?.Source);
        Assert.Null(coordinator.Token);
        Assert.Equal(PlacementSource.DesktopFallback, Step(501, Other)?.Source);
        Assert.Equal(PlacementSource.WindowAnchor, Step(502, Other)?.Source);
    }

    [Fact]
    public void FailedEnumerationRetriesOnlyAtBoundedCadence()
    {
        provider.Areas = [];
        Assert.Null(Step(0));
        provider.Areas = [Main];
        for (int index = 1; index < 250; index++) Assert.Null(Step(index));
        Assert.Equal(1, provider.Scans);
        Assert.NotNull(Step(250));
        Assert.Equal(2, provider.Scans);
    }

    [Fact]
    public void RevalidationClearsCursorVelocityAndRejectsUnusableDisplays()
    {
        coordinator.Select(PlacementMode.FollowCursor);
        coordinator.Observe(new(100, 100));
        Step(0, cursor: new(100, 100));
        coordinator.Revalidate();
        var current = new Position(800, 500);
        Assert.False(coordinator.Observe(current).Moved);
        Assert.Equal(new Position(828, 524), Step(10, cursor: current)?.Origin);
        Assert.Null(coordinator.Step(TimeSpan.Zero, TimeSpan.Zero, current, new(0, 0, 40, 50, 1), new(), null));
    }

    [Fact]
    public void SavedPointSurvivesCancellationAndTemporaryModeChanges()
    {
        provider.Areas = [Main, Left with { Device = "Left" }];
        var settings = new Settings(Placement: PlacementMode.StayHere, Location: new(1, "Left", .5, .5));
        coordinator.Select(settings.Placement);
        coordinator.Restore(settings.RestorePoint);
        Assert.False(coordinator.NeedsCursor(TimeSpan.Zero));
        var original = Step(0);
        Assert.Equal("Left", original?.Monitor.Device);
        coordinator.BeginPlacement(TimeSpan.Zero);
        coordinator.CancelPlacement();
        Assert.Equal(original, Step(3100, cursor: new(500, 500)));
        var follow = settings with { Placement = PlacementMode.FollowCursor };
        coordinator.Select(follow.Placement);
        coordinator.Restore(follow.RestorePoint);
        Step(3200, cursor: new(500, 500));
        coordinator.Select(settings.Placement);
        coordinator.Restore(settings.RestorePoint);
        Assert.Equal(original, Step(3300));
        coordinator.BeginPlacement(TimeSpan.FromMilliseconds(3300));
        Assert.Equal(new Position(500, 500), Step(6300, cursor: new(500, 500))?.Anchor);
        Assert.Null((settings with { RememberLocation = false }).RestorePoint);
        Assert.Null((settings with { Location = null }).RestorePoint);
    }

    [Fact]
    public void CoverAndWakeDoNotReleaseOrMoveTheSupport()
    {
        var policy = new VisibilityPolicy();
        var behavior = new BehaviorEngine(new());
        var original = Step(0, First);
        long token = coordinator.Token!.Value;
        behavior.Advance(TimeSpan.FromMinutes(3), false);
        foreach (int time in new[] { 250, 500, 750 })
        {
            var current = Step(time, Other);
            policy.Update(current, coordinator.Token, WindowSample.From(Other), true, new(), _ => true);
            Assert.Equal(original, current);
        }
        behavior.Wake();
        Assert.False(policy.ShouldRender);
        Assert.Equal(BehaviorState.Curious, behavior.State);
        Assert.Equal(original, Step(1000, Other));
        Assert.Equal(token, coordinator.Token);
        Assert.Equal(1, provider.Acquired);
    }

    public PlacementTests()
    {
        coordinator = new(provider, geometry);
        coordinator.Select(PlacementMode.DesktopCompanion);
    }

    private Placement? Step(int milliseconds, WindowSnapshot? foreground = null, Position cursor = default, Settings? settings = null) =>
        coordinator.Step(TimeSpan.FromMilliseconds(milliseconds), TimeSpan.FromMilliseconds(50), cursor, Screen,
            settings ?? new(), foreground == null ? null : WindowSample.From(foreground));

    [Theory]
    [InlineData(PlacementMode.FollowCursor)]
    [InlineData(PlacementMode.DesktopCompanion)]
    [InlineData(PlacementMode.StayHere)]
    public void SavesModeWithoutCoordinatesOrTokens(PlacementMode mode)
    {
        string path = Path.GetTempFileName();
        try
        {
            var settings = new Settings(-28, 13, new(), Appearance.RoyalAmethyst, 160, 60, mode);
            settings.Save(path);
            Assert.Equal(settings, Settings.Load(path));
            Assert.DoesNotContain("Token", File.ReadAllText(path));
            Assert.DoesNotContain("Anchor", File.ReadAllText(path));
            foreach (string json in new[] { "{}", "{\"Placement\":1}", "{\"Placement\":\"2\"}", "{\"Placement\":\"Bad\"}" })
            {
                File.WriteAllText(path, json);
                Assert.Equal(PlacementMode.FollowCursor, Settings.Load(path).Placement);
            }
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void CursorUsesExistingMotionAndOffsets()
    {
        Step(0, First);
        coordinator.Select(PlacementMode.FollowCursor);
        Assert.Null(provider.Active);
        var settings = new Settings(-99, 15, Responsiveness: 88);
        var follower = new Follower();
        var display = Screen with { SizeDip = settings.SizeDip };
        foreach (var cursor in new Position[] { new(200, 300), new(1919, 1079), new(0, 0) })
        {
            var result = Step(100, Other, cursor, settings)!.Value;
            Assert.Equal(PlacementSource.Cursor, result.Source);
            Assert.Equal(follower.Step(display, display.Target(cursor, settings), .05, 88), result.Origin);
        }
    }

    [Fact]
    public void AllApprovedAlphaAndReflectionsFitEnvelope()
    {
        int left = 384, top = 384, right = 0, bottom = 0;
        var pack = Character<object>.Load(Root, (size, bytes) =>
        {
            for (int index = 0; index < size * size; index++)
            {
                if (bytes[4 * index + 3] == 0) continue;
                int column = index % size, row = index / size;
                left = Math.Min(left, Math.Min(column, size - 1 - column));
                right = Math.Max(right, Math.Max(column + 1, size - column));
                top = Math.Min(top, row);
                bottom = Math.Max(bottom, row + 1);
            }
            return new object();
        }, Assert.Fail, true);
        Assert.NotNull(pack);
        Assert.Equal(PlacementGeometry.Sprite, new PixelBounds(left, top, right, bottom));
    }

    [Fact]
    public void SpanningEdgeUsesLocalScaleAndKeepsSuitableMonitor()
    {
        var spanning = First with { Bounds = new(-600, 90, 800, 700), Monitors = [Main, Left] };
        var location = geometry.Edge(spanning, 128)!.Value;
        Assert.Equal(new Position(-300, 90), location.Anchor);
        Assert.Equal(192, location.Size);
        Assert.Equal(Left, geometry.Edge(spanning with { Bounds = new(-600, 300, 800, 700) }, 128, Left.Bounds)!.Value.Monitor);
        Assert.Null(geometry.Edge(spanning with { Bounds = new(-50, 90, 800, 700) }, 128));
    }

    [Fact]
    public void TransparentMarginsPermitTighterFitButNotVisibleClipping()
    {
        var narrow = First with { Bounds = new(0, 119, 122, 400) };
        Assert.Equal(new Position(61, 119), geometry.Edge(narrow, 128)!.Value.Anchor);
        Assert.Null(new PlacementGeometry(true).Edge(narrow, 128));
        Assert.Null(geometry.Edge(narrow with { Bounds = new(0, 117, 122, 400) }, 128));
        Assert.Null(geometry.Edge(narrow with { Bounds = new(0, 119, 121, 400) }, 128));
    }

    [Fact]
    public void KeepsAttachmentAcrossFocusMoveResizeAndPreferences()
    {
        var initial = Step(0, First);
        Assert.Equal(initial, Step(49, Other));
        Assert.Equal(0, provider.Reads);
        provider.Sample = WindowSample.From(First with { Bounds = new(200, 400, 1200, 850) });
        Assert.Equal(new Position(700, 400), Step(50, Other)!.Value.Anchor);
        var changed = Step(51, Other, settings: new(Appearance: Appearance.RoyalAmethyst, SizeDip: 192))!.Value;
        Assert.Equal(new Position(700, 400), changed.Anchor);
        Assert.Equal(192, changed.Size);
        Assert.Equal(101L, coordinator.Token);
        Assert.Equal(1, provider.Acquired);
        Assert.Equal(0, provider.Scans);
    }

    [Theory]
    [InlineData(WindowStatus.Minimized)]
    [InlineData(WindowStatus.Cloaked)]
    [InlineData(WindowStatus.Unavailable)]
    [InlineData(WindowStatus.InvalidBounds)]
    public void LostWindowFallsBackBeforeFreshAcquisition(WindowStatus status)
    {
        Step(0, First);
        provider.Sample = WindowSample.Unavailable(status);
        var fallback = Step(100, Other)!.Value;
        Assert.Equal(PlacementSource.DesktopFallback, fallback.Source);
        Assert.Contains(status.ToString(), coordinator.Reason);
        Assert.Null(provider.Active);
        Assert.Equal(fallback, Step(599, Other, new(-500, 500)));
        Assert.Equal(PlacementSource.WindowAnchor, Step(600, Other)!.Value.Source);
        Assert.Equal(102L, coordinator.Token);
    }

    [Fact]
    public void RevokedTokenAndLostClearanceCannotRetainOldEdge()
    {
        Step(0, First);
        provider.Active = null;
        Assert.Equal(PlacementSource.DesktopFallback, Step(60)!.Value.Source);
        Step(600, First);
        provider.Sample = WindowSample.From(First with { Bounds = Main.WorkArea, Maximized = true });
        Assert.Equal(PlacementSource.DesktopFallback, Step(700)!.Value.Source);
        Assert.Null(coordinator.Token);
    }

    [Fact]
    public void FullscreenAndMaximizedFallbackIsStableAndRevalidates()
    {
        var fallback = Step(0, First with { Bounds = Main.Bounds }, new(-300, 500))!.Value;
        Assert.Equal(Left, fallback.Monitor);
        Assert.True(fallback.Anchor.Y < Left.WorkArea.Bottom);
        Assert.Equal(fallback, Step(249, First with { Bounds = Main.WorkArea, Maximized = true }, new(200, 500)));
        Assert.Equal(1, provider.Scans);
        provider.Areas = [Main];
        Assert.Equal(Main, Step(250)!.Value.Monitor);
        provider.Areas = [];
        Assert.Null(Step(500));
    }

    [Fact]
    public void StayHereCapturesCancelsClampsAndSurvivesPause()
    {
        var initial = Step(0, First)!.Value;
        coordinator.Select(PlacementMode.StayHere);
        Assert.Equal(initial.Anchor, Step(1, Other)!.Value.Anchor);
        coordinator.BeginPlacement(TimeSpan.Zero);
        Assert.Equal(initial.Anchor, Step(2999, cursor: new(-500, 100))!.Value.Anchor);
        coordinator.CancelPlacement();
        Assert.Equal(initial.Anchor, Step(3000)!.Value.Anchor);
        coordinator.BeginPlacement(TimeSpan.FromSeconds(4));
        var placed = Step(7000, cursor: new(-1599, -199))!.Value;
        Assert.Equal(Left, placed.Monitor);
        Assert.True(placed.Origin.X + 6 >= Left.WorkArea.Left && placed.Origin.Y + 55 >= Left.WorkArea.Top);
        Assert.Equal(placed, Step(7400, First, new(800, 400)));
        coordinator.BeginPlacement(TimeSpan.FromSeconds(8));
        coordinator.Pause();
        Assert.Null(coordinator.Deadline);
        Assert.Null(Step(12000, First));
        coordinator.Resume();
        Assert.Equal(placed, Step(13000));
        provider.Areas = [Main];
        Assert.Equal(Main, Step(14000)!.Value.Monitor);
    }

    [Fact]
    public void StationarySamplingRequestsPointerOnlyForInitializationAndDeadline()
    {
        coordinator.Select(PlacementMode.StayHere);
        Assert.True(coordinator.NeedsCursor(default));
        Step(0, cursor: new(500, 400));
        coordinator.BeginPlacement(default);
        Assert.False(coordinator.NeedsCursor(TimeSpan.FromMilliseconds(2999)));
        Assert.True(coordinator.NeedsCursor(TimeSpan.FromSeconds(3)));
        coordinator.CursorUnavailable();
        Assert.Null(coordinator.Deadline);
        Assert.Equal(new Position(500, 400), Step(3100)!.Value.Anchor);
        coordinator.Pause();
        coordinator.Select(PlacementMode.FollowCursor);
        Assert.False(coordinator.NeedsCursor(TimeSpan.FromSeconds(4)));
        coordinator.Resume();
        Assert.True(coordinator.NeedsCursor(TimeSpan.FromSeconds(4)));
    }

    [Fact]
    public void PauseReleasesAndRequiresFreshForeground()
    {
        Step(0, First);
        coordinator.Pause();
        Assert.Null(provider.Active);
        Assert.Null(Step(1000, Other));
        Assert.Equal(0, provider.Reads + provider.Scans);
        coordinator.Resume();
        Assert.Equal(PlacementSource.DesktopFallback, Step(1100)!.Value.Source);
        Assert.Equal(Left, Step(1400, Other)!.Value.Monitor);
    }

    [Fact]
    public void StationaryCursorDoesNotInterruptSitTransitionOrSleep()
    {
        var pack = Character<object>.Load(Root, (_, _) => new object(), Assert.Fail, true)!;
        var visual = new VisualCoordinator(pack.Clips, new Random(1));
        var behavior = new BehaviorEngine(new());
        void Advance(int milliseconds)
        {
            var input = coordinator.Observe(new(milliseconds, 100));
            var elapsed = TimeSpan.FromMilliseconds(milliseconds);
            behavior.Advance(elapsed, input.Moved);
            visual.Update(behavior, input.Facing, elapsed);
        }
        Advance(0);
        Advance(15000);
        Assert.Equal(AnimationId.ReclineToSit, visual.Active);
        coordinator.Select(PlacementMode.StayHere);
        Advance(50);
        Assert.Equal(AnimationId.ReclineToSit, visual.Active);
        Advance(105000);
        Assert.Equal(BehaviorState.Sleeping, behavior.State);
        coordinator.Select(PlacementMode.FollowCursor);
        Advance(10);
        Assert.Equal(BehaviorState.Sleeping, behavior.State);
        Advance(20);
        Assert.Equal(BehaviorState.Curious, behavior.State);
    }
}
