using Elvin.Core;
using Xunit;

namespace Elvin.Core.Tests;

public class DesktopExperienceTests
{
    private sealed class Entry : IStartupEntry
    {
        public string? Value;
        public int Writes;
        public bool Denied, Ignore, Unreadable;
        public string? Read() => Unreadable ? throw new IOException() : Value;
        public void Write(string? command)
        {
            Writes++;
            if (Denied) throw new UnauthorizedAccessException();
            if (!Ignore) Value = command;
        }
    }

    private static readonly string Executable = Path.GetFullPath(Path.Combine("My Apps", "Elvin.App.exe"));

    [Fact]
    public void StartupQuotesAndUpdatesOneEntryOnlyOnRequest()
    {
        var entry = new Entry();
        var startup = new StartupRegistration(entry, Executable);
        Assert.Equal(StartupStatus.Disabled, startup.Status());
        Assert.True(startup.Set(true));
        Assert.True(startup.Set(true));
        Assert.Equal(1, entry.Writes);
        Assert.Equal($"\"{Executable}\"", entry.Value);
        Assert.True(startup.Set(false));
        Assert.Null(entry.Value);
    }

    [Fact]
    public void StaleRegistrationRequiresExplicitRepair()
    {
        var entry = new Entry { Value = "obsolete" };
        var startup = new StartupRegistration(entry, Executable);
        Assert.Equal(StartupStatus.OutdatedOrInvalid, startup.Status());
        Assert.Equal(0, entry.Writes);
        Assert.True(startup.Set(true));
        Assert.Equal(StartupStatus.Registered, startup.Status());
    }

    [Fact]
    public void StartupDoesNotAssumeSuccess()
    {
        var entry = new Entry { Denied = true };
        var startup = new StartupRegistration(entry, Executable);
        Assert.False(startup.Set(true));
        entry.Denied = false;
        entry.Ignore = true;
        Assert.False(startup.Set(true));
        entry.Unreadable = true;
        Assert.Equal(StartupStatus.Unavailable, startup.Status());
        Assert.False(startup.Set(true));
    }

    [Fact]
    public void SmokeAndInvalidHostsCannotRegister()
    {
        var entry = new Entry();
        Assert.False(new StartupRegistration(entry, Executable, true).Set(true));
        Assert.False(new StartupRegistration(entry, "Elvin.App.exe").Set(true));
        Assert.False(new StartupRegistration(entry, Path.GetFullPath("dotnet.exe")).Set(true));
        Assert.Equal(0, entry.Writes);
    }

    private static readonly MonitorArea Left = new(new(-1600, -100, 0, 900), new(-1600, -100, 0, 860), 96, "Left");
    private static readonly MonitorArea Main = new(new(0, 0, 1920, 1080), new(0, 40, 1920, 1080), 144, "Main");
    private static readonly Placement Edge = new(new(-1000, 200), 384, Left, PlacementSource.WindowAnchor);
    private static readonly WindowSample Full = WindowSample.From(new(1, Left.Bounds, false, [Left]));
    private static readonly Layer Support = new(true, WindowStatus.Eligible, Left.Bounds);
    private static readonly Layer Above = new(false, WindowStatus.Eligible, new(-900, 330, -710, 560));
    private readonly VisibilityPolicy policy = new();

    [Fact]
    public void NormalizedAnchorUsesDeviceAndCurrentWorkArea()
    {
        var geometry = new PlacementGeometry();
        var original = geometry.Desktop([Main, Left], 128, new(-800, 380), true)!.Value;
        var saved = SavedLocation.Capture(original);
        Assert.Equal(new SavedLocation(1, "Left", .5, .5), saved);
        var changed = new MonitorArea(new(-2000, 0, 0, 1200), new(-1900, 0, 0, 1100), 192, "Left");
        var restored = saved.Restore(geometry, [Main, changed], 160)!.Value;
        Assert.Equal(320, restored.Size);
        Assert.Equal(new Position(-950, 550), restored.Anchor);
    }

    [Fact]
    public void MissingMonitorFallsBackAndClamps()
    {
        var saved = new SavedLocation(1, "Absent", 0, 0);
        var placement = saved.Restore(new(true), [Main], 192)!.Value;
        Assert.Equal(Main.WorkArea.TopLeft, placement.Origin);
        Assert.Null(saved.Restore(new(), [], 128));
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{\"Version\":1,\"X\":0}")]
    [InlineData("{\"Version\":2,\"X\":0,\"Y\":0}")]
    [InlineData("{\"Version\":1,\"X\":1.2,\"Y\":0}")]
    [InlineData("{\"Version\":1,\"X\":\"invalid\",\"Y\":0}")]
    public void InvalidLocationDoesNotDiscardLegacyFields(string json)
    {
        string path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "{\"OffsetX\":-44,\"Location\":" + json + "}");
            Assert.Equal(new Settings(OffsetX: -44), Settings.Load(path));
            var settings = new Settings(RememberLocation: false, HideFullscreen: false, HideObscured: false,
                Location: new(1, "Left", .5, .6));
            settings.Save(path);
            Assert.Equal(settings, Settings.Load(path));
            (settings with { Location = null }).Save(path);
            Assert.Null(Settings.Load(path).Location);
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData(WindowStatus.Hidden)]
    [InlineData(WindowStatus.Cloaked)]
    [InlineData(WindowStatus.Minimized)]
    [InlineData(WindowStatus.OwnWindow)]
    [InlineData(WindowStatus.Shell)]
    [InlineData(WindowStatus.Unavailable)]
    public void IneligibleLayersAreIgnored(WindowStatus status) =>
        Assert.False(Occlusion.Covered(Edge, [Above with { Status = status }, Support]));

    [Fact]
    public void OnlyHigherLayersIntersectingSpriteOrSupportCount()
    {
        Assert.True(Occlusion.Covered(Edge, [Above, Support]));
        Assert.True(Occlusion.Covered(Edge, [Above with { Bounds = new(-900, 540, -700, 545) }, Support]));
        Assert.False(Occlusion.Covered(Edge, [Support, Above]));
        Assert.False(Occlusion.Covered(Edge, [Above]));
        Assert.False(Occlusion.Covered(Edge, [Above with { Bounds = new(-1000, 200, -616, 309) }, Support]));
        Assert.False(Occlusion.Covered(Edge with { Source = PlacementSource.FixedLocation }, [Above, Support]));
    }

    [Fact]
    public void FullscreenChecksPlacementDisplayAndWaitsForStableExit()
    {
        policy.Update(Edge, 1, WindowSample.From(new(2, Left.WorkArea, true, [Left])), true, new(), _ => false);
        Assert.True(policy.ShouldRender);
        policy.Update(Edge, 1, Full, true, new(), _ => false);
        Assert.Equal(Suppression.Fullscreen, policy.Reasons);
        policy.Update(Edge, 1, WindowSample.Unavailable(WindowStatus.OwnWindow), true, new(), _ => false);
        Assert.False(policy.ShouldRender);
        policy.Update(Edge, 1, default, true, new(), _ => false);
        Assert.True(policy.ShouldRender);
        policy.Update(Edge with { Monitor = Main }, 1, Full, true, new(), _ => false);
        Assert.True(policy.ShouldRender);
    }

    [Fact]
    public void SuppressionReasonsComposeWithoutOverridingManualHide()
    {
        policy.Manual = true;
        for (int index = 0; index < 2; index++) policy.Update(Edge, 7, Full, true, new(), _ => true);
        Assert.Equal(Suppression.Fullscreen | Suppression.Manual | Suppression.Obscured, policy.Reasons);
        for (int index = 0; index < 2; index++) policy.Update(Edge, 7, default, true, new(), _ => false);
        Assert.Equal(Suppression.Manual, policy.Reasons);
        policy.Pause();
        Assert.Equal(Suppression.Paused | Suppression.Manual, policy.Reasons);
        policy.Manual = false;
        Assert.False(policy.ShouldRender);
        policy.Update(null, null, default, true, new(), _ => throw new InvalidOperationException());
        Assert.Equal(Suppression.NoPlacement, policy.Reasons);
    }

    [Fact]
    public void SamplingIsBoundedAndDoesNotRenderOrResetInactivityWhileCovered()
    {
        var behavior = new BehaviorEngine(new());
        int reads = 0, renders = 0;
        for (int tick = 0; tick < 500; tick++)
        {
            behavior.Advance(TimeSpan.FromMilliseconds(250), false);
            policy.Update(Edge, 9, default, tick % 2 == 0, new(), _ => { reads++; return true; });
            if (policy.ShouldRender) renders++;
        }
        Assert.Equal(250, reads);
        Assert.Equal(2, renders);
        Assert.Equal(BehaviorState.Sleeping, behavior.State);
        policy.Update(Edge, 9, default, true, new(), _ => false);
        Assert.False(policy.ShouldRender);
        policy.Update(Edge, 9, default, true, new(), _ => false);
        Assert.True(policy.ShouldRender);
        policy.Update(Edge, 9, Full, true, new(HideFullscreen: false, HideObscured: false), _ => throw new InvalidOperationException());
        Assert.True(policy.ShouldRender);
    }
}
