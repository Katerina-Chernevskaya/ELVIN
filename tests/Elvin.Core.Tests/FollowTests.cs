using Elvin.Core;
using Xunit;

namespace Elvin.Core.Tests;

public class FollowTests
{
    private static readonly Display Monitor = new(-1920, -300, 0, 780, 1.5);

    [Fact]
    public void ScalesOffsetsOnNegativeDesktop()
    {
        Assert.Equal(72, Monitor.Size);
        Assert.Equal(new Position(-970, -115), Monitor.Target(new(-1000, -100), new(20, -10)));
    }

    [Fact]
    public void FlipsAtBottomRightAndClampsExtremeOffsets()
    {
        Assert.Equal(new Position(-115, 671), Monitor.Target(new(-1, 779), new()));
        Assert.Equal(new Position(-1920, -300), Monitor.Target(new(-1, 779), new(int.MaxValue, int.MaxValue)));
    }

    [Fact]
    public void MovementDependsOnElapsedTimeNotTickCount()
    {
        var first = new Follower();
        var second = new Follower();
        Position target = new(-400, 200);
        first.Step(Monitor, new(-800, 200), 0);
        second.Step(Monitor, new(-800, 200), 0);
        var halfway = first.Step(Monitor, target, .05);
        Assert.InRange(halfway.X, -799, -401);
        Assert.Equal(second.Step(Monitor, target, .1).X, first.Step(Monitor, target, .05).X, 8);
        Assert.Equal(target, first.Step(Monitor, target, 1));
    }

    [Fact]
    public void ChangingDisplaySkipsVirtualDesktopGaps()
    {
        var follower = new Follower();
        follower.Step(Monitor, new(-800, 0), 0);
        Position target = new(700, 350);
        Assert.Equal(target, follower.Step(new(0, 0, 1920, 1080, 1), target, .01));
    }

    [Fact]
    public void CreatesDefaultsAndPreservesMalformedSettings()
    {
        string path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        try
        {
            Assert.Equal(new Settings(), Settings.Load(path));
            Assert.True(File.Exists(path));
            File.WriteAllText(path, "{\"OffsetX\":-12}");
            Assert.Equal(new Settings(-12, 24), Settings.Load(path));
            File.WriteAllText(path, "{");
            Assert.Equal(new Settings(), Settings.Load(path));
            Assert.Equal("{", File.ReadAllText(path));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
