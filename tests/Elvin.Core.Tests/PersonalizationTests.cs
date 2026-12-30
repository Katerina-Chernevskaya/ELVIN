using Elvin.Core;
using Xunit;

namespace Elvin.Core.Tests;

public class PersonalizationTests
{
    private static readonly Display Monitor = new(-1920, 0, 0, 1080, 1.5, 128);

    [Theory]
    [InlineData(int.MinValue, 125)]
    [InlineData(0, 125)]
    [InlineData(50, 75)]
    [InlineData(100, 25)]
    [InlineData(int.MaxValue, 25)]
    public void ResponseIsBoundedAndUsesElapsedTime(int response, int milliseconds)
    {
        Assert.Equal(milliseconds, Follower.SmoothingMilliseconds(response));
        var follower = new Follower();
        follower.Step(Monitor, new(-900, 100), 0);
        var position = follower.Step(Monitor, new(-500, 100), .075, response);
        Assert.Equal(-500 - 400 * Math.Exp(-75d / milliseconds), position.X, 8);
    }

    [Fact]
    public void SignedOffsetsStayInLogicalUnits()
    {
        Assert.Equal(new Position(-970, 185), Monitor.Target(new(-1000, 200), new(20, -10)));
        Assert.Equal(new Position(-1030, 215), Monitor.Target(new(-1000, 200), new(-20, 10)));
    }

    [Fact]
    public void DefaultsMatchLegacyMotionAndBehavior()
    {
        var defaults = new Settings();
        Assert.Equal(new Settings(28, 24, null, Appearance.Original, 128, 50), defaults);
        Assert.Equal(75, Follower.SmoothingMilliseconds(defaults.Responsiveness));
        Assert.Equal(new BehaviorTiming(2, 15, 120, 1), defaults.Timing ?? new());
    }

    [Theory]
    [InlineData(1, 2, 3, 0)]
    [InlineData(1, 2, 3, 1)]
    [InlineData(2, 2, 3, 1)]
    [InlineData(2, 3, 3, 1)]
    [InlineData(2, 3, 86401, 1)]
    [InlineData(double.NaN, 3, 4, 1)]
    public void InvalidTimingCannotPartiallyApply(double idle, double sitting, double sleeping, double curious)
    {
        var invalid = new BehaviorTiming(idle, sitting, sleeping, curious);
        Assert.False(invalid.IsValid);
        Assert.NotNull(invalid.ValidationError);
        var engine = new BehaviorEngine(new());
        Assert.Throws<ArgumentOutOfRangeException>(() => engine.UpdateTiming(invalid));
        engine.Advance(TimeSpan.FromSeconds(2), false);
        Assert.Equal(BehaviorState.Idle, engine.State);
    }

    [Fact]
    public void TimingEditsRetainInactivityAndPreservePause()
    {
        var engine = new BehaviorEngine(new());
        engine.Advance(TimeSpan.FromSeconds(20), false);
        engine.UpdateTiming(new(3, 10, 19, .5));
        Assert.Equal(BehaviorState.Sleeping, engine.State);
        Assert.Equal(TimeSpan.FromSeconds(1), engine.Age);
        engine.UpdateTiming(new(5, 30, 60));
        Assert.Equal(BehaviorState.Idle, engine.State);
        Assert.Equal(TimeSpan.FromSeconds(15), engine.Age);
        engine.Pause();
        engine.UpdateTiming(new(1, 2, 3, .001));
        Assert.Equal(BehaviorState.Paused, engine.State);
        engine.Resume();
        engine.Advance(TimeSpan.FromSeconds(1), false);
        Assert.Equal(BehaviorState.Idle, engine.State);
    }

    [Fact]
    public void AlertFinishesOnceAtOriginalDurationAndNextWakeUsesNewTiming()
    {
        var engine = new BehaviorEngine(new());
        var player = new AnimationPlayer();
        int transitions = 0, completed = 0;
        player.Transitioned += (_, _) => transitions++;
        player.Completed += _ => completed++;
        AnimationFrame Step(double seconds, bool moved)
        {
            var elapsed = TimeSpan.FromSeconds(seconds);
            engine.Advance(elapsed, moved);
            return player.Update(engine, Facing.Right, elapsed)!.Value;
        }
        Step(15, true);
        var halfway = Step(.5, false);
        engine.UpdateTiming(new(2, 4, 6, .25));
        Assert.Equal(halfway, Step(0, false));
        Assert.Equal(1, transitions);
        Assert.Equal(0, completed);
        Assert.Equal(AnimationId.Trot, Step(.5, false).Clip.Id);
        Assert.Equal(2, transitions);
        Assert.Equal(1, completed);
        Assert.Equal(TimeSpan.FromSeconds(.25), Step(4, true).Clip.Duration);
        Step(.25, false);
        Assert.Equal(2, completed);
    }

    [Fact]
    public void PreferencesRoundTripAndRecoverFieldsIndependently()
    {
        string path = Path.GetTempFileName();
        try
        {
            var chosen = new Settings(-70, 90, new(3, 8, 100, .25), Appearance.RoyalAmethyst, 160, 89);
            chosen.Save(path);
            Assert.Equal(chosen, Settings.Load(path));
            File.WriteAllText(path, """{"OffsetX":-70,"Timing":{"IdleSeconds":3},"SizeDip":160}""");
            Assert.Equal(new Settings(-70, 24, new(3), Appearance.Original, 160, 50), Settings.Load(path));
            File.WriteAllText(path, """{"OffsetX":-70,"OffsetY":[],"Responsiveness":101,"Timing":{"IdleSeconds":"bad"},"Appearance":"RoyalAmethyst"}""");
            Assert.Equal(new Settings(-70, 24, null, Appearance.RoyalAmethyst), Settings.Load(path));
            File.WriteAllText(path, """{"Responsiveness":"fast","SizeDip":96}""");
            Assert.Equal(new Settings(SizeDip: 96), Settings.Load(path));
            File.WriteAllText(path, "{");
            Assert.Equal(new Settings(), Settings.Load(path));
            Assert.Equal("{", File.ReadAllText(path));
            Assert.ThrowsAny<IOException>(() => chosen.Save(Path.Combine(path, "settings.json")));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
